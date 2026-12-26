"""Independent offline localisation QA. No public site traffic or production profile.
Run: python qa/i18n-independent.py
Use --source <repo> for an independently extracted candidate; Edge is headless.
"""
from pathlib import Path
from playwright.sync_api import sync_playwright
import argparse, json, re, sys

ROOT = Path(__file__).resolve().parents[1]
BASE = 'https://luma.invalid/'
LANGS = ['ja', 'en', 'zh-Hans', 'zh-Hant', 'ko']
LAYOUTS = [(960, 650, 1.0), (1280, 800, 1.25), (1750, 1100, 1.5), (1920, 1080, 2.0)]
FIXTURE = [
    {'key':'video/fixture-qx1','kind':'like','title':'保存','author':'作者',
     'tags':['動画','fixture-日本語'], 'labels':['中国語','保存'],
     'memo':'これはテスト / 保持 / مرحبا / 中文 / 한글 / Ελληνικά / 🧪',
     'thumb':'','at':1700000000000,'opened':1700000001000,'duration':150,'seconds':71,'star':True},
    {'key':'video/fixture-qx2','kind':'pool','title':'作品','author':'fixture-creator',
     'tags':['推薦','fixture-日本語'],'labels':[],'memo':'合成 fixture','thumb':'',
     'at':1700000002000,'duration':155,'seconds':0,'star':False}
]
SITE_OUTPUT = []
errors = []
notices = []
def expect(condition, message):
    if not condition:
        errors.append(message)
        print('FAIL', message, flush=True)

def configure_page(context, ui):
    page = context.new_page()
    page.set_default_timeout(8000)
    externals = []
    def route(r):
        u = r.request.url
        name = u.removeprefix(BASE)
        target = ui / name
        if u.startswith(BASE) and name == Path(name).name and target.is_file():
            r.fulfill(path=target)
        else:
            if not u.startswith(BASE):
                externals.append(u.split('/')[2] if '/' in u else u[:50])
            r.abort()
    page.route('**/*',route)
    page.on('pageerror', lambda exc: errors.append('pageerror: '+str(exc)))
    page.on('dialog',lambda d:d.dismiss())
    page.add_init_script("""window.skipStartup=true;
      window.sent=[];window._host=[];
      window.ILAMA_OFFLINE_TEST=true;
      window.chrome.webview={postMessage:m=>sent.push(m),addEventListener:(k,fn)=>{if(k==='message')_host.push(fn)}};
      window.injectHost=(data)=>{for(const fn of _host)fn({data})};
    """)
    return page, externals

def set_boot(page,lang):
    page.add_init_script('window.ILAMA_BOOT_LOCALE='+json.dumps(lang)+';window.ILAMA_BOOT_PREFERENCE='+json.dumps(lang)+';')

def seed(page):
    page.wait_for_function('typeof db!=="undefined" && !!db')
    page.evaluate("""async fixture=>{
        await cacheReady;
        const tx=persist(fixture);
        await new Promise((res,rej)=>{tx.oncomplete=res;tx.onabort=rej});
        render();
        for(const site of ['fantia','fanbox']) circle.state[site].at=Date.now();
        circle.state.fantia.rows.set('100001',{site:'fantia',key:'fantia/100001',id:'100001',
             title:'保存',author:'作者',kind:'video',date:1700000000000,tags:['動画'],thumb:''});
        circle.state.fanbox.rows.set('100002',{site:'fanbox',key:'fanbox/100002',id:'100002',
             title:'作品',author:'fixture-creator',kind:'video',date:1700000001000,tags:['動画'],thumb:''});
        collections.set('following::',{checked:Date.now(),more:false,items:[
             {uid:'0001',author:'作者',handle:'fixture-creator'},
             {uid:'0002',author:'保存',handle:'fixture-creator-2'}
        ]});
        collections.set('playlists::',{checked:Date.now(),more:false,items:[]});
        collections.set('local',[{id:'fixture-list',title:'保存',items:[fixture[0]]}]);
    }""", FIXTURE)
    page.locator('#grid article').first.wait_for(state='visible')

def snapshots(page):
    # Visible individual text nodes / translated element attributes. Not whole body,
    # not videos, profiles or screenshots from external services.
    return page.evaluate("""()=>{
      let out=[];
      const visible=e=>e&&e.getClientRects().length>0&&getComputedStyle(e).visibility!=='hidden'&&
       !e.closest('[hidden],dialog:not([open]),[aria-hidden=true]');
      const walker=document.createTreeWalker(document.body,NodeFilter.SHOW_TEXT);
      while(walker.nextNode()){
        const n=walker.currentNode,e=n.parentElement,s=n.data.trim();
        if(s&&visible(e)&&!e.closest('script,style,svg,textarea,video,audio'))out.push({kind:'text',id:e.id||e.className||e.tagName,s})
      }
      for(const e of document.querySelectorAll('[title],[aria-label],[placeholder],select option')){
        if(!visible(e.tagName==='OPTION'?e.parentElement:e))continue;
        for(const k of ['title','aria-label','placeholder'])if(e.getAttribute(k))out.push({kind:k,id:e.id||e.className||e.tagName,s:e.getAttribute(k)});
        if(e.tagName==='OPTION')out.push({kind:'option',id:e.parentElement.id,s:e.textContent})
      }
      return out.map(x=>({...x,id:String(x.id),s:String(x.s).trim()}))
    }""")

def layout(page):
    return page.evaluate("""()=>{
      const root=document.documentElement;
      const visible=e=>e.getClientRects().length&&getComputedStyle(e).visibility!=='hidden'&&!e.closest('[hidden],dialog:not([open])');
      return {pageOverflow:Math.max(0,root.scrollWidth-root.clientWidth),
        cut:[...document.querySelectorAll('button,label,select,dialog,[role=group]')].filter(visible)
          .filter(e=>e.clientWidth>0 && (e.scrollWidth-e.clientWidth>4 || e.scrollHeight-e.clientHeight>8))
          .map(e=>({id:e.id||e.className,tag:e.tagName,text:(e.innerText||e.getAttribute('aria-label')||'').slice(0,80),
                   dw:e.scrollWidth-e.clientWidth,dh:e.scrollHeight-e.clientHeight})).slice(0,35)}
    }""")
def get_catalogs(ui):
    catalogs={}
    for lang in LANGS[1:]:
        path=ui/f'locale-{lang}.js'
        text=path.read_text(encoding='utf-8-sig')
        obj=json.loads(re.search(r'\]\s*=\s*(\{[\s\S]*\})\s*;\s*$',text).group(1))
        assert all(isinstance(k,str) and isinstance(v,str) and k and v for k,v in obj.items())
        catalogs[lang]=obj
    keys=set(catalogs['en'])
    def params(s):
        return sorted(re.findall(r'\{\d+\}',s))
    for lang, cat in catalogs.items():
        expect(set(cat)==keys,f'{lang} catalogue key parity: missing={len(keys-set(cat))}, extra={len(set(cat)-keys)}')
        wrong=[k for k,v in cat.items() if params(k)!=params(v)]
        expect(not wrong,f'{lang} placeholder parity {json.dumps(wrong[:8],ensure_ascii=True)}')
        print('CATALOG',lang,len(cat),'nonempty; placeholders',len(wrong),'errors',flush=True)
    # Verify exact imported C# string keys (same catalog loaded by native host).
    cs_keys=set()
    quote=re.compile(r'IlamaLanguage\.T\(\s*("(?:\\.|[^"\\])*")')
    for path in ui.parent.glob('src/**/*.cs'):
        for m in quote.finditer(path.read_text(encoding='utf-8-sig')):
            try:cs_keys.add(json.loads(m.group(1)))
            except ValueError: pass
    missing=sorted(cs_keys-keys)
    expect(not missing,'Native C# T catalogue missing '+json.dumps(missing[:24],ensure_ascii=True))
    print('NATIVE CATALOG',len(cs_keys),'literal keys checked; missing',len(missing),flush=True)
    return catalogs

def identify_remainders(lang,snap, dicts, screen):
    if lang=='ja':
        return
    translated=dicts[lang]
    allowed=['保存','作者','動画','作品','fixture','推薦','中国語','MMD','イラマ','Iwara','FANBOX','Fantia']
    # Report (rather than treat all CJK chars as failure): provided service names,
    # fixture collision cases and native names may be legitimately retained.
    for x in snap:
        s=x['s']; clean=s
        if s in ['保存','作者','動画','作品','中国語','推薦','日本語','简体中文','繁體中文','한국어',
                 'エロMMDTube','エロMMD動画館','俺の3D','MMD紳士保管庫']:continue
        for a in allowed:clean=clean.replace(a,'')
        key=s in translated and translated[s]!=s
        kana=bool(re.search(r'[ぁ-ゖァ-ヺ]',clean))
        ideographs=lang in ['en','ko'] and bool(re.search(r'[一-龯]', clean))
        if (key or kana or ideographs) and not any(mark in s for mark in ['fixture','مرحبا','Ελληνικά','これはテスト']):
            notices.append([lang,screen,x['kind'],x['id'],s,key])

def check_locale(browser,ui,lang,cats,layout_spec):
    w,h,dpr=layout_spec
    context=browser.new_context(viewport={'width':w,'height':h},device_scale_factor=dpr,service_workers='block')
    page,external=configure_page(context,ui);set_boot(page,lang)
    page.goto(BASE+'index.html')
    page.wait_for_function('typeof t==="function"')
    expect(page.locator('html').get_attribute('lang')==lang,f'{lang} html lang')
    sample_key='保存'
    expect(page.evaluate('(key)=>t(key)',sample_key)==(sample_key if lang=='ja' else cats[lang].get(sample_key,sample_key)),f'{lang} known key')
    expect(page.evaluate('()=>t("QA__missing_{0}","raw")')=='QA__missing_raw',f'{lang} missing-key fallback and substitution')
    seed(page)
    expect(page.locator('#grid h3').first.inner_text()=='保存',f'{lang} metadata title collision unchanged')
    expect(page.locator('#grid .meta').first.inner_text().startswith('作者'),f'{lang} metadata author unchanged')
    expect(page.locator('#grid .memo').first.inner_text().endswith(FIXTURE[0]['memo']),f'{lang} Unicode memo unchanged')
    expect(page.evaluate("""()=>rows.get('video/fixture-qx1').title==='保存'&&rows.get('video/fixture-qx1').tags[0]==='動画'"""),f'{lang} IDB/model fixture unchanged')
    def inspect(label):
        snap=snapshots(page);identify_remainders(lang,snap,cats,label)
        result=layout(page)
        expect(result['pageOverflow']<=3,f'{lang} {w}x{h}@{dpr} {label} horizontal page overflow {result["pageOverflow"]}')
        # Guide/settings are intentionally scrollable vertically. Flag only actual controls.
        cut=[r for r in result['cut'] if r['tag']!='DIALOG' or r['dw']>4]
        if cut:print('LAYOUT',lang,w,h,dpr,label,json.dumps(cut,ensure_ascii=True),flush=True)
    inspect('library')
    # Open real application controls, not isolated translation functions.
    page.locator('#grid article button.remove').first.click()
    expect(page.locator('#workTitle').inner_text()=='保存',f'{lang} dialog title unchanged')
    expect(page.locator('#memo').input_value()==FIXTURE[0]['memo'],f'{lang} edit memo unchanged')
    expect(page.locator('#labels').input_value()=='中国語、保存',f'{lang} labels unchanged')
    inspect('notes')
    page.locator('#details .close').click()
    page.locator('#grid article .toList').first.click()
    expect(page.locator('#listTarget').inner_text()=='保存',f'{lang} playlist dialog raw title')
    inspect('listPicker');page.locator('#listPicker .close').click()
    page.locator('#q').fill('保存')
    expect(page.locator('#q').input_value()=='保存',f'{lang} query raw preserved')
    expect(page.locator('#grid h3').count()==1,f'{lang} search with raw Japanese')
    page.locator('#q').fill('')
    page.evaluate("window.sent.length=0")
    # User data should never be transformed in bridge request. Fake URL intercepted
    # by local in-memory postMessage stub, never navigated.
    page.locator('#grid article a').first.click()
    expect(page.evaluate("sent.includes('https://www.iwara.tv/video/fixture-qx1')"),f'{lang} raw bridge URL')
    page.locator('[data-tab=rec]').click();inspect('recommendation')
    page.locator('#recStats').click();inspect('analysis')
    page.locator('#analysis .close').click()
    page.locator('[data-social=circle]').click()
    page.locator('.circleCard').first.wait_for(state='visible');inspect('circle')
    page.locator('[data-social=following]').click()
    page.locator('.creatorTile').first.wait_for(state='visible');inspect('following')
    expect(page.locator('.creatorTile strong').all_text_contents()==['作者','保存'],f'{lang} creator metadata unchanged')
    page.locator('[data-social=playlists]').click();inspect('playlists')
    page.locator('[data-social=external]').click();inspect('cross-search')
    page.locator('[data-social=chart]').click();inspect('charts')
    page.locator('[data-tab=like]').click()
    page.locator('#batch').click();inspect('batch')
    page.locator('#bulk .close').click()
    page.locator('#paste').click();inspect('importer')
    page.locator('#input').fill('https://www.iwara.tv/video/fixture-xyz')
    inspect('import-result')
    page.locator('#importer .close').click()
    page.evaluate("""()=>injectHost({exportMenu:true,localFile:"fixture-保存.mp4",ffmpeg:true,pos:10,duration:90,busy:false,official:false,hasSite:false,output:"C:/fixture/保存"})""")
    page.locator('#saveDialog').wait_for(state='visible')
    expect(page.locator('#localName').inner_text()=="fixture-保存.mp4",f'{lang} filename raw')
    expect(page.locator('#savePath').inner_text()=="C:/fixture/保存",f'{lang} output path raw')
    page.locator('[data-format=clip]').click()
    page.locator('#cutIn').fill('01:30');page.locator('#cutOut').fill('00:10')
    page.locator('#goExport').click();inspect('export-invalid-time')
    expect(bool(page.locator('#saveMessage').inner_text()),f'{lang} invalid time localized warning')
    page.locator('#saveDialog .close').click()
    page.locator('#help').click();inspect('guide');page.locator('#guide .close').click()
    page.locator('#options').click();inspect('settings')
    page.locator('#proxy').fill("https://fixture.invalid:1\nhttps://fixture.invalid:1")
    inspect('settings-proxy-error')
    expect(page.locator('#saveConfig').is_disabled(),f'{lang} duplicate proxy prevented')
    expect(bool(page.locator('#proxyWarning').inner_text()),f'{lang} duplicate proxy warning')
    page.locator('#proxy').fill('')
    select=page.locator('#appLanguage')
    expect(select.input_value()==lang,f'{lang} saved language preference')
    # Option values must be code identifiers, not localized labels.
    opts=select.locator('option').evaluate_all('os=>os.map(o=>o.value)')
    expect(set(opts)==set(LANGS+['auto']),f'{lang} language option codes')
    nextlang=LANGS[(LANGS.index(lang)+1)%len(LANGS)]
    page.evaluate('sent.length=0')
    select.select_option(nextlang)
    expect(page.evaluate('(code)=>sent.includes("language:"+code)',nextlang),f'{lang} language save bridge message')
    page.evaluate("""({target,prior})=>injectHost({languageState:true,languagePreference:target,languageCurrent:prior,languageSaved:true})""",{'target':nextlang,'prior':lang})
    expect(select.input_value()==nextlang,f'{lang} acknowledged preference')
    expect(page.locator('html').get_attribute('lang')==lang,f'{lang} locale stays stable until restart')
    inspect('settings-pending')
    select.select_option(lang)
    page.evaluate("""({target,prior})=>injectHost({languageState:true,languagePreference:target,languageCurrent:prior,languageSaved:false})""",{'target':nextlang,'prior':lang})
    expect(select.input_value()==nextlang,f'{lang} failed save rolls back selection')
    expect(bool(page.locator('#languageStatus').inner_text()),f'{lang} failed save warning')
    inspect('settings-save-failed')
    page.locator('#network .close').click()
    # Simulate a new process with the host-provided preference using same isolated
    # storage context. Native preference-file persistence is a separate GUI test.
    restarted,extra=configure_page(context,ui);set_boot(restarted,nextlang)
    restarted.goto(BASE+'index.html')
    restarted.wait_for_function('typeof db!=="undefined" && !!db')
    restarted.locator('#grid article').first.wait_for(state='visible')
    expect(restarted.locator('html').get_attribute('lang')==nextlang,f'{lang} restart applies {nextlang}')
    expect(restarted.locator('#grid h3').first.inner_text()=='保存',f'{lang} restart preserved IDB raw title')
    expect(restarted.evaluate("rows.get('video/fixture-qx1').memo")==FIXTURE[0]['memo'],f'{lang} restart preserved IDB raw memo')
    expect(not external and not extra,f'{lang} unexpected external requests {set(external+extra)} (all blocked)')
    misses=page.evaluate('()=>[...(window.ILAMAMissingKeys||[])]')
    if misses:
        for key in misses:notices.append([lang,'runtime','missing-t','',key,True])
    print('SCREEN-CHECK',lang,w,h,dpr,'PASS-TO-END',flush=True)
    context.close()

def main():
    parser=argparse.ArgumentParser();parser.add_argument('--source',type=Path,default=ROOT);parser.add_argument('--one',choices=LANGS)
    args=parser.parse_args();ui=args.source/'ui';cats=get_catalogs(ui)
    with sync_playwright() as p:
        browser=p.chromium.launch(channel='msedge',headless=True,args=['--disable-background-networking','--disable-sync','--no-first-run'])
        for lang in ([args.one] if args.one else LANGS):
            for spec in LAYOUTS:
                try:check_locale(browser,ui,lang,cats,spec)
                except Exception as e:
                    errors.append(f'{lang} {spec}: {e}')
                    print('ERROR',lang,spec,str(e).encode('ascii','backslashreplace').decode()[:240],flush=True)
        browser.close()
    unique=sorted(set(tuple(r) for r in notices));print('REMAINDERS UNIQUE',len(unique),flush=True)
    for n in unique:print('REMAINDER',json.dumps(n,ensure_ascii=True),flush=True)
    print('ERRORS',len(errors),flush=True)
    for e in errors:print('ERROR',str(e).encode('ascii','backslashreplace').decode()[:500],flush=True)
    return 1 if errors else 0
if __name__=='__main__':
    sys.exit(main())
