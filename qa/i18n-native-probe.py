"""Offline C# locale contract test. Uses a scratch EXE and WebView-free fixture.
Compile only src/App/Language.cs with Framework64 compiler, never start user ILAMA.
"""
from pathlib import Path
import argparse, json, os, re, shutil, subprocess, sys, tempfile

ROOT=Path(__file__).resolve().parents[1]
LANGS=['ja','en','zh-Hans','zh-Hant','ko']
SOURCE=r'''
using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;
class LocaleProbe {
  static int Main(string[] args) {
    try {
      Console.OutputEncoding=new UTF8Encoding(false);
      var ser=new JavaScriptSerializer();
      var path=args[1];
      var key=File.ReadAllText(path,Encoding.UTF8);
      string before=IlamaLanguage.Preference;
      string current=IlamaLanguage.Current;
      bool valid=IlamaLanguage.SavePreference("not-a-locale");
      string invalidAfter=IlamaLanguage.Preference;
      string translated=IlamaLanguage.T(key, 1234, "raw/路径/保存");
      string fallback=IlamaLanguage.T("QA__unknown_{0}","raw/路径/保存");
      var detected=new string[] {
        IlamaLanguage.Detect(CultureInfo.GetCultureInfo("ja-JP")),
        IlamaLanguage.Detect(CultureInfo.GetCultureInfo("zh-CN")),
        IlamaLanguage.Detect(CultureInfo.GetCultureInfo("zh-TW")),
        IlamaLanguage.Detect(CultureInfo.GetCultureInfo("zh-HK")),
        IlamaLanguage.Detect(CultureInfo.GetCultureInfo("ko-KR")),
        IlamaLanguage.Detect(CultureInfo.GetCultureInfo("fr-FR"))
      };
      bool saved=IlamaLanguage.SavePreference(args[2]);
      Console.WriteLine(ser.Serialize(new {
        before=before,current=current,invalid=valid,invalidAfter=invalidAfter,
        translated=translated,fallback=fallback,detected=detected,
        saved=saved,after=IlamaLanguage.Preference,
        stillCurrent=IlamaLanguage.Current,isolated=IlamaLanguage.Isolated
      }));
      return 0;
    } catch(Exception e) { Console.Error.WriteLine(e); return 1; }
  }
}
'''
def main():
    parser=argparse.ArgumentParser();parser.add_argument('--source',type=Path,default=ROOT)
    args=parser.parse_args()
    base=args.source; ui=base/'ui'
    maps={}
    for lang in LANGS[1:]:
        p=ui/f'locale-{lang}.js'; t=p.read_text(encoding='utf-8-sig')
        maps[lang]=json.loads(re.search(r'\]\s*=\s*(\{[\s\S]*\})\s*;\s*$',t).group(1))
    keys=[k for k in maps['en'] if set(re.findall(r'\{\d+\}',k))=={'{0}','{1}'}]
    assert keys,'No two-argument format key'
    key=keys[0]
    with tempfile.TemporaryDirectory(prefix='ILAMA-i18n-native-probe-') as d:
        d=Path(d);(d/'ui').mkdir()
        for lang in LANGS[1:]:shutil.copyfile(ui/f'locale-{lang}.js',d/'ui'/f'locale-{lang}.js')
        (d/'Probe.cs').write_text(SOURCE,encoding='utf-8')
        (d/'key.txt').write_text(key,encoding='utf-8')
        exe=d/'probe.exe'
        csc=Path(os.environ['WINDIR'])/'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
        subprocess.run([str(csc),'/nologo','/codepage:65001','/target:exe','/r:System.Web.Extensions.dll',
            '/out:'+str(exe),str(d/'Probe.cs'),str(base/'src/App/Language.cs')],check=True)
        for i,lang in enumerate(LANGS):
            with tempfile.TemporaryDirectory(prefix='ILAMA-i18n-test-') as profile:
                profile=Path(profile);fn=profile/'language.txt';fn.write_text(lang,encoding='utf-8')
                target=LANGS[(i+1)%len(LANGS)]
                launch=[str(exe),'--i18n-test='+str(profile),str(d/'key.txt')]
                def run(nextcode):
                    out=subprocess.run(launch+[nextcode],capture_output=True,check=True,timeout=20).stdout
                    return json.loads(out.decode('utf-8-sig'))
                data=run(target)
                assert data['isolated'] and data['before']==lang and data['current']==lang, data
                assert not data['invalid'] and data['invalidAfter']==lang, data
                assert data['fallback']=='QA__unknown_raw/路径/保存', data
                expected=(key if lang=='ja' else maps[lang][key]).replace('{0}','1234').replace('{1}','raw/路径/保存')
                assert data['translated']==expected, (lang,data,expected)
                assert data['detected']==['ja','zh-Hans','zh-Hant','zh-Hant','ko','en'],data
                assert data['saved'] and data['after']==target and data['stillCurrent']==lang, data
                assert fn.read_text(encoding='utf-8')==target
                restarted=run(lang)
                assert restarted['current']==target and restarted['before']==target and restarted['stillCurrent']==target, restarted
                assert fn.read_text(encoding='utf-8')==lang
                print('NATIVE',lang,'catalog, exact dynamic UTF-8, auto detection, invalid rejection, atomic persistence, restart PASS',flush=True)
        fail=subprocess.run([str(exe),'--i18n-test=invalid',str(d/'key.txt'),'en'],capture_output=True,timeout=20)
        assert fail.returncode!=0,'Invalid relative test path was accepted'
        print('NATIVE invalid relative test directory rejected',flush=True)
    return 0
if __name__=='__main__':sys.exit(main())
