using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

// Language settings never alter library/cookie/account data, URLs, or site text.
static class IlamaLanguage {
    static readonly string[] supported={"auto","ja","en","zh-Hans","zh-Hant","ko"};
    static readonly string realFolder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"LumaDesktop");
    internal static readonly bool Isolated=Environment.GetCommandLineArgs().Skip(1).Any(a=>a.StartsWith("--i18n-test",StringComparison.Ordinal));
    internal static readonly string DataFolder=ResolveFolder();
    static readonly string preferenceFile=Path.Combine(DataFolder,"language.txt");
    internal static string Preference{get;private set;}
    internal static string Current{get;private set;}
    internal static CultureInfo Culture{get;private set;}
    static readonly Dictionary<string,string> catalog=new Dictionary<string,string>(StringComparer.Ordinal);

    static IlamaLanguage(){
        Preference=Directory.Exists(DataFolder)&&!Isolated?"ja":"auto";
        try{
            if(File.Exists(preferenceFile)){
                var value=File.ReadAllText(preferenceFile,Encoding.UTF8).Trim();
                if(Valid(value))Preference=value;
            }else SavePreference(Preference);
        }catch{}
        Current=Preference=="auto"?Detect(CultureInfo.CurrentUICulture):Preference;
        Culture=CultureInfo.GetCultureInfo(Current=="zh-Hans"?"zh-CN":Current=="zh-Hant"?"zh-TW":Current=="ja"?"ja-JP":Current=="ko"?"ko-KR":"en-US");
        if(Current=="ja")return;
        try{
            var path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"ui","locale-"+Current+".js");
            string source=File.ReadAllText(path,Encoding.UTF8);
            var match=Regex.Match(source,@"\]\s*=\s*(\{[\s\S]*\})\s*;\s*$");
            if(match.Success){
                var data=new JavaScriptSerializer{MaxJsonLength=16000000}.Deserialize<Dictionary<string,string>>(match.Groups[1].Value);
                foreach(var p in data)if(!String.IsNullOrWhiteSpace(p.Value))catalog[p.Key]=p.Value;
            }
        }catch{}
    }
    static string ResolveFolder(){
        if(!Isolated)return realFolder;
        var args=Environment.GetCommandLineArgs().Skip(1).Where(a=>a.StartsWith("--i18n-test=",StringComparison.Ordinal)).ToArray();
        if(args.Length!=1)throw new ArgumentException("Use --i18n-test=<absolute temporary test folder>");
        var value=args[0].Substring("--i18n-test=".Length);
        if(!Path.IsPathRooted(value))throw new ArgumentException("Test folder must be absolute.");
        var absolute=Path.GetFullPath(value).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);
        var parent=Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);
        if(!String.Equals(Path.GetDirectoryName(absolute),parent,StringComparison.OrdinalIgnoreCase)
            ||!Regex.IsMatch(Path.GetFileName(absolute),@"^ILAMA-i18n-test-[A-Za-z0-9_-]+$"))
            throw new ArgumentException("Use an ILAMA-i18n-test-* directory directly under TEMP.");
        var probe=new DirectoryInfo(absolute);
        while(probe!=null){
            if(probe.Exists&&(probe.Attributes&FileAttributes.ReparsePoint)!=0)
                throw new ArgumentException("Test directories must not use junctions or symlinks.");
            probe=probe.Parent;
        }
        if(Directory.Exists(absolute))CheckTestTree(new DirectoryInfo(absolute));
        return absolute;
    }
    static void CheckTestTree(DirectoryInfo dir){
        foreach(var item in dir.EnumerateFileSystemInfos()){
            if((item.Attributes&FileAttributes.ReparsePoint)!=0)
                throw new ArgumentException("Reparse points are not allowed in the test profile.");
            if((item.Attributes&FileAttributes.Directory)!=0)CheckTestTree(new DirectoryInfo(item.FullName));
        }
    }
    internal static bool Valid(string code){return supported.Contains(code);}
    internal static string Detect(CultureInfo culture){
        string code=culture.Name;
        if(code.StartsWith("zh",StringComparison.OrdinalIgnoreCase)){
            if(code.IndexOf("Hant",StringComparison.OrdinalIgnoreCase)>=0||
                new[]{"zh-TW","zh-HK","zh-MO"}.Contains(code,StringComparer.OrdinalIgnoreCase))return "zh-Hant";
            return "zh-Hans";
        }
        if(code.StartsWith("ja",StringComparison.OrdinalIgnoreCase))return "ja";
        if(code.StartsWith("ko",StringComparison.OrdinalIgnoreCase))return "ko";
        return "en";
    }
    internal static bool SavePreference(string code){
        if(!Valid(code))return false;
        string staged=preferenceFile+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            Directory.CreateDirectory(DataFolder);
            File.WriteAllText(staged,code,new UTF8Encoding(false));
            if(File.Exists(preferenceFile))File.Replace(staged,preferenceFile,null);else File.Move(staged,preferenceFile);
            Preference=code;
            return true;
        }catch{return false;}
        finally{try{if(File.Exists(staged))File.Delete(staged);}catch{}}
    }
    static string EnglishCount(string template,object[] args){
        return Regex.Replace(template,@"(\{(\d+)\}\s+)(matching candidates|items|pages|candidates|posts|sites|creators|frames|videos|articles|tabs|likes|times|proxies|playlists|works|details|types)\b",m=>{
            int index;decimal n;
            if(!Int32.TryParse(m.Groups[2].Value,out index)||index>=args.Length||
                !Decimal.TryParse(Convert.ToString(args[index],CultureInfo.InvariantCulture),NumberStyles.Number,CultureInfo.InvariantCulture,out n)||n!=1)return m.Value;
            string word=m.Groups[3].Value,lower=word.ToLowerInvariant();
            string one=lower=="proxies"?"proxy":lower.Substring(0,lower.Length-1);
            if(Char.IsUpper(word[0]))one=Char.ToUpperInvariant(one[0])+one.Substring(1);
            return m.Groups[1].Value+one;
        },RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    }
    internal static string T(string japanese,params object[] args){
        string localized;
        string value=catalog.TryGetValue(japanese,out localized)?localized:japanese;
        if(args.Length==0)return value;
        if(Current=="en"&&localized!=null)value=EnglishCount(value,args);
        try{return String.Format(Culture,value,args);}
        catch(FormatException){return String.Format(Culture,japanese,args);}
    }
}
