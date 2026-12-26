using System;
using System.IO;
using System.Linq;
using System.Reflection;

// Compile the production preference and command dispatcher with only its
// local bridge replaced by a recorder. No WebView, normal profile or service.
partial class Luma {
    readonly string folder;
    object reply;
    internal Luma(string dataFolder){folder=dataFolder;LoadNewTabFocusPreference();}
    void Post(object data){reply=data;}
    internal bool Command(string command){reply=null;return NewTabFocusCommand(command);}
    internal object Get(string name){return reply==null?null:reply.GetType().GetProperty(name).GetValue(reply,null);}
    internal bool Enabled{get{return FocusNewTabFromContextMenu;}}
}
internal static class FocusPreferenceProbe {
    static void Check(bool condition,string message){if(!condition)throw new InvalidOperationException(message);}
    static void State(Luma app,bool enabled,bool saved,bool read){
        Check((bool)app.Get("newTabFocusState"),"ack discriminator");
        Check((bool)app.Get("newTabFocusEnabled")==enabled,"ack enabled");
        Check((bool)app.Get("newTabFocusSaved")==saved,"ack saved");
        Check((bool)app.Get("newTabFocusRead")==read,"ack read");
        Check(app.Enabled==enabled,"effective preference");
    }
    static int Main(string[] args){
        try{
            string root=Path.GetFullPath(args.Single());
            Check(Path.GetFileName(root).StartsWith("focus-preference-native-",StringComparison.Ordinal),"isolated test directory required");
            var profile=Path.Combine(root,"profile");Directory.CreateDirectory(profile);
            var path=Path.Combine(profile,"new-tab-focus.txt");var old=Path.Combine(profile,"options.json");
            File.WriteAllText(old,"{\"fixture\":true}");
            var app=new Luma(profile);
            Check(app.Command("newTabFocus:get"),"get command");State(app,true,false,true);
            Check(!File.Exists(path),"default must not force a settings write");
            Check(app.Command("newTabFocus:off"),"off command");State(app,false,true,true);
            Check(File.ReadAllText(path)=="off","off persisted");
            app=new Luma(profile);app.Command("newTabFocus:get");State(app,false,false,true);
            app.Command("newTabFocus:on");State(app,true,true,true);Check(File.ReadAllText(path)=="on","on persisted");
            app=new Luma(profile);app.Command("newTabFocus:get");State(app,true,false,true);
            Check(app.Command("newTabFocus:unknown")&&app.Get("newTabFocusState")==null&&app.Enabled,"invalid command must not write");
            Check(!app.Command("config:test"),"unrelated config command");
            app.Command("newTabFocus:off");State(app,false,true,true);
            using(var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.None)){
                app.Command("newTabFocus:on");State(app,false,false,true);
            }
            Check(File.ReadAllText(path)=="off","failed write must not change disk");
            Check(!Directory.EnumerateFiles(profile,"*.tmp").Any(),"no leftover staged files");
            foreach(var invalid in new[]{"","unknown","OFF",new string('x',90)}){
                File.WriteAllText(path,invalid);app=new Luma(profile);app.Command("newTabFocus:get");State(app,true,false,true);
            }
            File.Delete(path);Directory.CreateDirectory(path);
            app=new Luma(profile);app.Command("newTabFocus:get");State(app,true,false,false);
            app.Command("newTabFocus:off");State(app,true,false,false);
            Check(Directory.Exists(path),"directory conflict untouched");
            Check(File.ReadAllText(old)=="{\"fixture\":true}","unrelated options unchanged");
            Console.WriteLine("PASS missing/invalid default, immediate ON/OFF acknowledgement, restart persistence, invalid command, locked-file rollback, cleanup, conflict, old options untouched");
            return 0;
        }catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
    }
}
