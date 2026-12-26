using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;
using System.Globalization;
using System.Collections.Generic;
using System.Reflection;

// The exact storage source is compiled with this standalone probe; no Luma,
// WebView, browser profile, network, real account, or user file is opened.
// Optional candidate assembly reflection tests only the pure URL predicate
// inside an explicit isolated TEMP profile, never the application entrypoint.
static class TabStashStoreProbe {
    static int checks,serial;
    static readonly JavaScriptSerializer json=new JavaScriptSerializer{MaxJsonLength=TabStashStore.MaxBytes};
    static string workspace;
    static void Check(bool value,string label){
        if(!value)throw new Exception("FAIL "+label);
        checks++;Console.WriteLine("PASS "+label);
    }
    static string NewFolder(string label){
        string path=Path.Combine(workspace,(++serial).ToString("D3")+"-"+label);Directory.CreateDirectory(path);return path;
    }
    static string Primary(string dir){return Path.Combine(dir,"tab-stash.json");}
    static string Backup(string dir){return Primary(dir)+".bak";}
    static string Id(){return Guid.NewGuid().ToString("N");}
    static bool FixtureUrl(int kind,string url){return kind==5&&(url=="https://fixture.invalid/a"||url=="https://fixture.invalid/b");}
    static TabStashEntry Item(string title="Synthetic title",string address="https://fixture.invalid/a"){
        return new TabStashEntry{id=Id(),kind=5,title=title,url=address};
    }
    static TabStashGroup Group(params TabStashEntry[] entries){
        return new TabStashGroup{id=Id(),createdAt=DateTime.UtcNow.ToString("o",CultureInfo.InvariantCulture),tabs=entries};
    }
    static TabStashDocument Doc(params TabStashGroup[] groups){return new TabStashDocument{version=1,groups=groups};}
    static TabStashStore Store(string dir){return new TabStashStore(dir,FixtureUrl);}
    static void NoStages(string dir,string label){Check(Directory.GetFiles(dir,"tab-stash.json.*.tmp").Length==0,label);}
    static void Write(string p,string content){File.WriteAllText(p,content,new UTF8Encoding(false));}
    static void Invalid(string label,byte[] bytes){
        string dir=NewFolder(label);var path=Primary(dir);File.WriteAllBytes(path,bytes);
        var s=Store(dir);
        Check(!s.Readable,label+" rejected");
        Check(!s.TrySave(Doc(Group(Item())))&&File.ReadAllBytes(path).SequenceEqual(bytes),label+" cannot be overwritten");
        NoStages(dir,label+" no stages");
    }
    static void Invalid(string label,string value){Invalid(label,Encoding.UTF8.GetBytes(value));}
    static void Policy(string app){
        var asm=Assembly.LoadFrom(app);
        var method=asm.GetType("Luma",true).GetMethod("TabStashSafeUrl",BindingFlags.Static|BindingFlags.NonPublic);
        Func<int,string,bool> allowed=(k,u)=>(bool)method.Invoke(null,new object[]{k,u});
        Check(allowed(5,"https://www.iwara.tv/videos?sort=date&page=2"),"official canonical approved list");
        Check(allowed(5,"https://iwara.tv/video/abc123"),"official canonical work");
        Check(allowed(0,"https://sinsimmd.com/")&&allowed(1,"https://erommdtube.com/")&&allowed(2,"https://oreno3d.com/")&&allowed(3,"https://ero-mmd.com/"),"four directory roots");
        Check(allowed(4,"https://www.youtube.com/watch?v=abcdefghijk")&&allowed(4,"https://synthetic.fanbox.cc/posts/12345")&&allowed(4,"https://fantia.jp/posts/12345"),"existing exact recognized service works");
        foreach(var u in new[]{null,"about:blank","javascript:alert(1)","file:///C:/fixture","data:text/html,fixture",
            "http://www.iwara.tv/videos","https://outside.invalid/demo","https://www.iwara.tv:444/videos",
            "https://fixture@www.iwara.tv/videos","https://www.iwara.tv/videos#fragment","https://www.iwara.tv/videos?session=fixture-only",
            "https://www.iwara.tv/videos?sort=date&unknown=1","https://www.iwara.tv/videos?query=x%26access_token%3Dfixture",
            "https://www.iwara.tv/login","https://www.iwara.tv/signin","https://www.iwara.tv/%6cogin",
            "https://www.iwara.tv/%256cogin","https://www.iwara.tv/auth/callback","https://www.iwara.tv/checkout",
            "https://www.iwara.tv/age_confirmation/confirm","https://www.iwara.tv/videos?query="+new string('x',2100)})
            Check(!allowed(5,u),"unsafe official route denied #"+checks);
        Check(!allowed(0,"https://www.iwara.tv/videos")&&!allowed(5,"https://sinsimmd.com/"),"kind/host mismatch denied");
        Check(!allowed(4,"https://fantia.jp/")&&!allowed(4,"https://www.fanbox.cc/")&&!allowed(4,"https://accounts.google.com/signin"),"service browse/auth not saved");
        Check(!allowed(-1,"https://www.iwara.tv/")&&!allowed(6,"https://www.iwara.tv/"),"invalid kind denied");
        Check(!allowed(5,"https://luma.invalid/tab-stash-fixture/a"),"synthetic URL not accepted without fixture flag");
        var pickMethod=asm.GetType("Luma",true).GetMethod("SelectInstantStashAddress",BindingFlags.Static|BindingFlags.NonPublic);
        Func<int,string,string,string,string,string> pick=(k,initial,current,requested,last)=>
            (string)pickMethod.Invoke(null,new object[]{k,initial,current,requested,last});
        const string one="https://www.iwara.tv/videos",two="https://www.iwara.tv/video/abc123",three="https://www.iwara.tv/video/def456";
        Check(pick(5,one,null,null,null)==one,"instant lazy/init known URL");
        Check(pick(5,one,"about:blank",null,null)==one,"instant blank initial renderer");
        Check(pick(5,one,two,null,null)==two,"actual canonical URL preferred over initial");
        Check(pick(5,one,two,three,two)==three,"in-flight safe navigation uses known destination, not prior page");
        Check(pick(5,one,"about:blank",three,null)==three,"initial pending safe destination");
        Check(pick(5,one,"about:blank",null,two)==two,"blank renderer retains last meaningful safe address");
        Check(pick(5,one,"https://www.iwara.tv/login",three,null)=="","actual login never replaced with prior/requested safe URL");
        Check(pick(5,one,two,"https://www.iwara.tv/login",two)=="","unsafe in-flight login target not saved as prior URL");
        Check(pick(5,one,"about:blank","https://outside.invalid/",two)=="","unsafe pending origin never falls back");
        Check(pick(5,one,"about:blank",null,"https://www.iwara.tv/oauth/callback")=="","last observed credential route is not replaced with initial URL");
        Check(pick(5,one,"https://outside.invalid/",null,two)=="","meaningful unsafe actual URL leaves tab out");
        Check(pick(5,one,two,"https://www.iwara.tv/videos?session=fixture-only",two)=="","unsafe pending query not saved");
        Check(pick(5,one,two,null,"https://www.iwara.tv/login")==two,"now safe actual document can be saved without extra protection");
        Check(pick(4,"https://www.youtube.com/watch?v=abcdefghijk",null,null,null)=="https://www.youtube.com/watch?v=abcdefghijk","known pending service work eligible");
        Check(pick(4,"https://fantia.jp/",null,null,null)=="","unknown service start is not a work URL");
        Check(pick(5,null,null,null,null)=="","no known safe address leaves tab out");
    }
    [STAThread] static int Main(string[] args){
        try{
            workspace=Path.GetFullPath(args[0]);
            Check(Directory.Exists(workspace)&&Path.GetFileName(workspace).StartsWith("ILAMA-tab-stash-store-",StringComparison.Ordinal),"dedicated synthetic workspace");
            var dir=NewFolder("normal");
            var legacy=Path.Combine(dir,"tab-groups.json");
            var legacyBytes=Encoding.UTF8.GetBytes("[{\"name\":\"Synthetic group\",\"links\":[\"https://fixture.invalid/a\"],\"color\":2}]");
            File.WriteAllBytes(legacy,legacyBytes);
            var s=Store(dir);
            Check(s.Readable&&s.Data.groups.Length==0&&!File.Exists(Primary(dir)),"missing archive is empty without write");
            TabStashEntry a=Item("Synthetic A <tag>"),b=Item("Synthetic B duplicate"),c=Item("Synthetic C","https://fixture.invalid/b");
            var g=Group(a,b,c);
            Check(s.TrySave(Doc(g))&&s.Readable,"initial atomic save");
            var firstBytes=File.ReadAllBytes(Primary(dir));
            Check(!File.Exists(Backup(dir)),"initial generation has no previous backup");
            var reopened=Store(dir);
            Check(reopened.Readable&&reopened.Data.groups[0].id==g.id&&reopened.Data.groups[0].tabs.Select(t=>t.id).SequenceEqual(new[]{a.id,b.id,c.id}),"restart preserves batch and stable IDs/order");
            Check(reopened.Data.groups[0].tabs[0].url==reopened.Data.groups[0].tabs[1].url&&reopened.Data.groups[0].tabs[0].title!=reopened.Data.groups[0].tabs[1].title,"same URL distinct item/title");
            var kept=new TabStashGroup{id=g.id,createdAt=g.createdAt,tabs=new[]{a,c}};
            Check(reopened.TrySave(Doc(kept)),"atomic individual removal");
            Check(File.ReadAllBytes(Backup(dir)).SequenceEqual(firstBytes),"backup equals previous valid generation");
            Check(Store(dir).Data.groups[0].tabs.Select(t=>t.id).SequenceEqual(new[]{a.id,c.id}),"removal round-trip");
            var second=File.ReadAllBytes(Primary(dir));
            Check(reopened.TrySave(Doc()),"atomic whole-batch removal");
            Check(Store(dir).Readable&&Store(dir).Data.groups.Length==0&&File.ReadAllBytes(Backup(dir)).SequenceEqual(second),"empty archive and one-generation backup");
            Check(File.ReadAllBytes(legacy).SequenceEqual(legacyBytes),"old group file unchanged byte for byte");
            NoStages(dir,"normal writes leave no staging");
            // Duplicate IDs/unknown fields/malformed data must invalidate the
            // entire file, not silently drop entries and later overwrite it.
            Invalid("bad-json","{");
            Invalid("duplicate-json-key","{\"version\":2,\"version\":1,\"groups\":[]}");
            Invalid("escaped-duplicate-key","{\"\\u0076ersion\":2,\"version\":1,\"groups\":[]}");
            Invalid("single-quote-syntax","{'version':1,'groups':[]}");
            Invalid("unquoted-key","{version:1,\"groups\":[]}");
            Invalid("trailing-comma","{\"version\":1,\"groups\":[],}");
            Invalid("duplicate-nested-key","{\"version\":1,\"groups\":[{\"id\":\"bad\",\"id\":\"other\",\"createdAt\":\"2026-12-26T00:00:00Z\",\"tabs\":[]}]}");
            Invalid("unknown-version","{\"version\":2,\"groups\":[]}");
            Invalid("unknown-field","{\"version\":1,\"groups\":[],\"future\":true}");
            Invalid("null-list","{\"version\":1,\"groups\":null}");
            Invalid("invalid-utf8",new byte[]{0xff,0xfe,0x00,0xff});
            Invalid("oversize",new byte[TabStashStore.MaxBytes+1]);
            Invalid("empty-file",new byte[0]);
            var duplicate=Group(Item(),Item());duplicate.tabs[1].id=duplicate.tabs[0].id;
            Invalid("duplicate-item-id",json.Serialize(Doc(duplicate)));
            var duplicateGroup=Group(Item());var secondGroup=Group(Item());secondGroup.id=duplicateGroup.id;
            Invalid("duplicate-group-id",json.Serialize(Doc(duplicateGroup,secondGroup)));
            var colliding=Group(Item());colliding.tabs[0].id=colliding.id;
            Invalid("cross-kind-id-collision",json.Serialize(Doc(colliding)));
            var badDate=Group(Item());badDate.createdAt="2026-12-26";
            Invalid("bad-date",json.Serialize(Doc(badDate)));
            var localDate=Group(Item());localDate.createdAt="2026-12-26T00:00:00+09:00";
            Invalid("non-utc-date",json.Serialize(Doc(localDate)));
            var badUrl=Group(Item("unsafe","https://outside.invalid/"));
            Invalid("disallowed-url",json.Serialize(Doc(badUrl)));
            var badKind=Group(Item());badKind.tabs[0].kind=0;
            Invalid("kind-mismatch",json.Serialize(Doc(badKind)));
            Invalid("control-title",json.Serialize(Doc(Group(Item("bad\ntitle")))));
            Invalid("oversize-title",json.Serialize(Doc(Group(Item(new string('x',TabStashStore.MaxTitle+1))))));
            Invalid("invalid-id",json.Serialize(Doc(new TabStashGroup{id="invalid",createdAt=g.createdAt,tabs=new[]{a}})));
            Invalid("empty-group",json.Serialize(Doc(Group())));
            // Read-only/locked/collision and stale snapshots never overwrite
            // previous bytes, and unsuccessful updates don't modify Data.
            var lockedDir=NewFolder("lock");var locked=Store(lockedDir);var initial=Doc(Group(Item()));
            Check(locked.TrySave(initial),"lock fixture initial save");
            var prev=File.ReadAllBytes(Primary(lockedDir));
            using(var file=new FileStream(Primary(lockedDir),FileMode.Open,FileAccess.Read,FileShare.None)){
                Check(!locked.TrySave(Doc())&&locked.Data.groups.Length==1,"locked save fails without in-memory loss");
            }
            Check(File.ReadAllBytes(Primary(lockedDir)).SequenceEqual(prev),"locked primary bytes unchanged");
            NoStages(lockedDir,"locked failure leaves no stages");
            var readOnly=Store(lockedDir);
            File.SetAttributes(Primary(lockedDir),FileAttributes.ReadOnly);
            try{
                Check(readOnly.Readable&&!readOnly.TrySave(Doc())&&readOnly.Data.groups.Length==1,"read-only archive cannot be replaced");
            }finally{File.SetAttributes(Primary(lockedDir),FileAttributes.Normal);}
            Check(File.ReadAllBytes(Primary(lockedDir)).SequenceEqual(prev),"read-only primary unchanged");
            var stale=Store(lockedDir);
            var other=Doc(Group(Item("external synthetic edit","https://fixture.invalid/b")));
            Write(Primary(lockedDir),json.Serialize(other));var foreign=File.ReadAllBytes(Primary(lockedDir));
            Check(!stale.TrySave(Doc())&&!stale.Readable&&File.ReadAllBytes(Primary(lockedDir)).SequenceEqual(foreign),"stale snapshot never overwrites external edit");
            var missing=NewFolder("missing-primary");File.WriteAllBytes(Backup(missing),prev);
            var protectedBackup=Store(missing);
            Check(!protectedBackup.Readable&&!protectedBackup.TrySave(Doc())&&!File.Exists(Primary(missing))&&File.ReadAllBytes(Backup(missing)).SequenceEqual(prev),"missing primary with backup remains recoverable");
            var collision=NewFolder("backup-dir");var bs=Store(collision);Check(bs.TrySave(initial),"backup-dir initial save");
            var bsBytes=File.ReadAllBytes(Primary(collision));Directory.CreateDirectory(Backup(collision));
            Check(!bs.TrySave(Doc())&&bs.Data.groups.Length==1&&File.ReadAllBytes(Primary(collision)).SequenceEqual(bsBytes),"backup collision protects primary");
            NoStages(collision,"backup collision leaves no stages");
            var primaryDir=NewFolder("primary-dir");Directory.CreateDirectory(Primary(primaryDir));var ps=Store(primaryDir);
            Check(!ps.Readable&&!ps.TrySave(initial)&&Directory.Exists(Primary(primaryDir)),"primary directory not replaced");
            var invalidNext=Store(lockedDir);
            Check(!invalidNext.TrySave(Doc(duplicate))&&invalidNext.Readable&&File.ReadAllBytes(Primary(lockedDir)).SequenceEqual(foreign),"invalid prospective document not written");
            Check(invalidNext.TrySave(Doc(Group(Item("recovered")))),"subsequent valid commit succeeds");
            if(args.Length>1&&!args[1].StartsWith("--",StringComparison.Ordinal)){
                Check(args.Any(a0=>a0.StartsWith("--i18n-test=",StringComparison.Ordinal)),"optional native policy requires isolated profile");
                Policy(Path.GetFullPath(args[1]));
            }
            Console.WriteLine("PASS "+checks+" isolated archive storage and routing assertions");return 0;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}
