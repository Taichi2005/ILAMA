using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;

// Loads only the candidate assembly's preference/route helpers. No Window,
// profile, WebView, network requests, user files or application startup.
static class NewTabFocusNativeProbe {
    static Type preference,luma;
    static int checks;
    static void Check(bool value,string label){
        if(!value)throw new Exception("FAIL "+label);
        checks++;Console.WriteLine("PASS "+label);
    }
    static object Make(string folder){
        return Activator.CreateInstance(preference,BindingFlags.Instance|BindingFlags.NonPublic,null,new object[]{folder},null);
    }
    static bool Get(object p,string name){
        return (bool)preference.GetProperty(name,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(p,null);
    }
    static bool Enabled(object p){return Get(p,"Enabled");}
    static bool ReadOk(object p){return Get(p,"ReadOk");}
    static bool Save(object p,bool yes){
        return (bool)preference.GetMethod("Save",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(p,new object[]{yes});
    }
    static void Load(object p){preference.GetMethod("Load",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(p,null);}
    static bool Route(int kind,string url){
        return (bool)luma.GetMethod("DirectoryPopupEligible",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{kind,url});
    }
    static bool Safe(string url){
        return (bool)luma.GetMethod("Safe",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{url});
    }
    static string Data(string root,string leaf){string p=Path.Combine(root,leaf);Directory.CreateDirectory(p);return p;}
    static string Pref(string folder){return Path.Combine(folder,"new-tab-focus.txt");}
    static void NoTemps(string folder,string label){
        Check(Directory.GetFiles(folder,"new-tab-focus.txt.*.tmp").Length==0,label);
    }
    [STAThread] static int Main(string[] args){
        try{
            var assembly=Assembly.LoadFrom(Path.GetFullPath(args[0]));
            preference=assembly.GetType("NewTabFocusPreference",true);
            luma=assembly.GetType("Luma",true);
            string root=Path.GetFullPath(args[1]);
            Check(Path.GetFileName(root).StartsWith("ILAMA-focus-native-",StringComparison.Ordinal)&&Directory.Exists(root),"dedicated synthetic workspace");
            var folder=Data(root,"normal");string path=Pref(folder);
            var p=Make(folder);
            Check(Enabled(p)&&ReadOk(p)&&!File.Exists(path),"missing preference defaults ON without writing");
            var absent=Make(Path.Combine(root,"absent"));
            Check(Enabled(absent)&&ReadOk(absent)&&!Directory.Exists(Path.Combine(root,"absent")),"missing folder defaults ON without writing");
            var sentinel=Path.Combine(folder,"options.json");File.WriteAllText(sentinel,"{\"synthetic\":true}");
            Check(Save(p,false)&&!Enabled(p)&&ReadOk(p),"OFF persists and applies immediately");
            Check(File.ReadAllBytes(path).SequenceEqual(Encoding.ASCII.GetBytes("off")),"OFF plain exact value");
            Check(!Enabled(Make(folder))&&ReadOk(Make(folder)),"fresh independent instance reads OFF");
            Check(Save(p,true)&&Enabled(p)&&File.ReadAllText(path)=="on","ON atomic replacement");
            Check(Enabled(Make(folder)),"fresh independent instance reads ON");
            Check(File.ReadAllText(sentinel)=="{\"synthetic\":true}","legacy options.json untouched");
            NoTemps(folder,"normal writes leave no staging files");
            foreach(var bad in new[]{"","OFF","unknown","false","{\"focus\":false}","offx",new string('x',80)}){
                File.WriteAllText(path,bad,new UTF8Encoding(false));
                var x=Make(folder);
                Check(Enabled(x)&&ReadOk(x),"malformed/large value defaults ON len="+bad.Length);
            }
            File.WriteAllText(path," off \r\n",new UTF8Encoding(true));
            var locked=Make(folder);Check(!Enabled(locked)&&ReadOk(locked),"UTF-8 BOM/line-end legacy tolerance");
            Check(Save(locked,false),"prepare exact OFF");
            using(var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.None)){
                Check(!Save(locked,true)&&!Enabled(locked)&&ReadOk(locked),"locked write fails without in-memory false success");
                var retry=Make(folder);
                Check(Enabled(retry)&&!ReadOk(retry),"locked read reports failure and preserves safe default");
                NoTemps(folder,"locked save leaves no staging file");
            }
            Check(File.ReadAllText(path)=="off","locked save preserves old file");
            Load(locked);Check(!Enabled(locked)&&ReadOk(locked),"load after unlock retains OFF");
            Check(Save(locked,true)&&Enabled(locked),"save recovers after unlock");
            var directory=Data(root,"directory-collision");Directory.CreateDirectory(Pref(directory));
            var collision=Make(directory);
            Check(Enabled(collision)&&!ReadOk(collision),"directory collision is read error");
            Check(!Save(collision,false)&&Enabled(collision)&&Directory.Exists(Pref(directory)),"directory collision is fail-closed without replacement");
            NoTemps(directory,"directory collision leaves no staging file");
            var badFolder=Path.Combine(root,"file-as-folder");File.WriteAllText(badFolder,"synthetic");
            var wrong=Make(badFolder);
            Check(!Save(wrong,false)&&Enabled(wrong)&&File.ReadAllText(badFolder)=="synthetic","parent-file collision leaves previous data untouched");
            // Pure string routing; these constants are NOT opened or fetched.
            var hosts=new[]{"sinsimmd.com","erommdtube.com","oreno3d.com","ero-mmd.com"};
            var details=new[]{"/blog-entry-123.html","/movies/123","/movies/123/","/123-4/"};
            for(int k=0;k<4;k++){
                string origin="https://"+hosts[k];
                Check(Route(k,origin+"/?page=2"),"directory ordinary same-origin list "+k);
                Check(!Route(k,origin+details[k]),"directory detail not converted to background "+k);
                Check(!Route(k,"https://outside.invalid/demo")&&!Route(k,"http://"+hosts[k]+"/demo"),"directory external/non-HTTPS denied "+k);
                Check(!Route(k,"https://"+hosts[k]+":444/demo")&&!Route(k,"https://fixture@"+hosts[k]+"/demo"),"directory credential/port denied "+k);
                Check(!Route(k,"https://"+hosts[k]+".invalid/demo")&&!Route(k,"javascript:alert(1)")&&!Route(k,null),"directory deceptive/malformed destinations denied "+k);
            }
            Check(!Route(3,"https://ero-mmd.com/synthetic/#ilama-card"),"directory marked detail preserves existing special route");
            Check(!Route(4,"https://www.iwara.tv/demo")&&!Route(-1,"https://outside.invalid/demo"),"service/auth and invalid tab kinds excluded");
            Check(Safe("https://www.iwara.tv/fixture")&&Safe("https://iwara.tv/fixture"),"official existing safe allowlist");
            Check(!Safe("https://outside.invalid/fixture")&&!Safe("https://www.iwara.tv:444/fixture")&&!Safe("https://fixture@www.iwara.tv/fixture"),"official existing external/port/credential deny");
            Console.WriteLine("PASS "+checks+" native preference and pure-route assertions");
            return 0;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}
