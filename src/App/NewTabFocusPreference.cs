using System;
using System.IO;
using System.Text;

// An independent, backwards-compatible preference. Older ILAMA versions can
// rewrite options.json without discarding this setting. No browsing data is saved.
internal sealed class NewTabFocusPreference {
    readonly string path;
    internal bool Enabled { get; private set; }
    internal bool ReadOk { get; private set; }
    internal NewTabFocusPreference(string dataFolder) {
        path=Path.Combine(dataFolder,"new-tab-focus.txt");
        Load();
    }
    static bool RegularFileOrMissing(string file) {
        try {
            var attributes=File.GetAttributes(file);
            if((attributes&(FileAttributes.Directory|FileAttributes.ReparsePoint))!=0)
                throw new IOException("Preference is not a regular file.");
            return true;
        } catch(FileNotFoundException) { return false; }
        catch(DirectoryNotFoundException) { return false; }
    }
    internal void Load() {
        Enabled=true;ReadOk=true; // Existing installations keep foreground behavior.
        try {
            if(!RegularFileOrMissing(path))return;
            // Only a tiny exact value, not a settings document or external input.
            if(new FileInfo(path).Length>64)return;
            var value=File.ReadAllText(path,Encoding.UTF8).Trim();
            Enabled=value!="off";
        } catch { ReadOk=false; }
    }
    internal bool Save(bool enabled) {
        string staged=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            bool exists=RegularFileOrMissing(path);
            File.WriteAllText(staged,enabled?"on":"off",new UTF8Encoding(false));
            if(exists)File.Replace(staged,path,null);else File.Move(staged,path);
            Enabled=enabled;ReadOk=true;
            return true;
        } catch { return false; }
        finally { try { if(File.Exists(staged))File.Delete(staged); } catch {} }
    }
}

partial class Luma {
    NewTabFocusPreference newTabFocusPreference;
    bool FocusNewTabFromContextMenu {
        get { return newTabFocusPreference==null||newTabFocusPreference.Enabled; }
    }
    void LoadNewTabFocusPreference() {
        newTabFocusPreference=new NewTabFocusPreference(folder);
    }
    bool NewTabFocusCommand(string cmd) {
        if(!cmd.StartsWith("newTabFocus:",StringComparison.Ordinal))return false;
        if(newTabFocusPreference==null)LoadNewTabFocusPreference();
        bool saved=false;
        if(cmd=="newTabFocus:get") {
            if(!newTabFocusPreference.ReadOk)newTabFocusPreference.Load();
        } else if(cmd=="newTabFocus:on"||cmd=="newTabFocus:off") {
            saved=newTabFocusPreference.Save(cmd=="newTabFocus:on");
        } else return true;
        Post(new {newTabFocusState=true,newTabFocusEnabled=newTabFocusPreference.Enabled,
            newTabFocusSaved=saved,newTabFocusRead=newTabFocusPreference.ReadOk});
        return true;
    }
}
