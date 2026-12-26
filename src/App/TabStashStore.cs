using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

// Local URL/title archive only. Kept entirely separate from tab-groups.json,
// browser profiles, library data and browser history.
internal sealed class TabStashEntry {
    public string id {get;set;}
    public string title {get;set;}
    public string url {get;set;}
    public int kind {get;set;}
}
internal sealed class TabStashGroup {
    public string id {get;set;}
    public string createdAt {get;set;}
    public TabStashEntry[] tabs {get;set;}
}
internal sealed class TabStashDocument {
    public int version {get;set;}
    public TabStashGroup[] groups {get;set;}
}
internal sealed class TabStashStore {
    internal const int MaxBytes=8*1024*1024,MaxGroups=500,MaxItems=4000,MaxTitle=200,MaxUrl=2000;
    readonly string folder,path,backup;
    readonly Func<int,string,bool> validUrl;
    readonly JavaScriptSerializer json=new JavaScriptSerializer{MaxJsonLength=MaxBytes,RecursionLimit=16};
    static readonly UTF8Encoding utf8=new UTF8Encoding(false,true);
    byte[] expected;
    internal bool Readable {get;private set;}
    internal TabStashDocument Data {get;private set;}
    static TabStashDocument Empty(){return new TabStashDocument{version=1,groups=new TabStashGroup[0]};}
    internal TabStashStore(string folder,Func<int,string,bool> validUrl){
        this.folder=Path.GetFullPath(folder);
        this.validUrl=validUrl;
        path=Path.Combine(this.folder,"tab-stash.json");
        backup=path+".bak";
        Data=Empty();Load();
    }
    static FileAttributes? Attributes(string file){
        try{return File.GetAttributes(file);}
        catch(FileNotFoundException){return null;}
        catch(DirectoryNotFoundException){return null;}
    }
    void CheckFolder(){
        var a=Attributes(folder);
        if(a.HasValue&&((a.Value&FileAttributes.Directory)==0||(a.Value&FileAttributes.ReparsePoint)!=0))
            throw new IOException("Invalid archive directory.");
    }
    static FileAttributes? CheckFile(string file,bool writable){
        var a=Attributes(file);
        if(a.HasValue&&((a.Value&(FileAttributes.Directory|FileAttributes.ReparsePoint))!=0||
            writable&&(a.Value&FileAttributes.ReadOnly)!=0))
            throw new IOException("Archive is not a regular writable file.");
        return a;
    }
    static byte[] ReadFile(string file){
        if(!CheckFile(file,false).HasValue)return null;
        using(var stream=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read)){
            long length=stream.Length;
            if(length<=0||length>MaxBytes)throw new IOException("Archive size is outside bounds.");
            var bytes=new byte[(int)length];
            int n=0;while(n<bytes.Length){int got=stream.Read(bytes,n,bytes.Length-n);if(got<=0)throw new EndOfStreamException();n+=got;}
            if(stream.ReadByte()!=-1)throw new IOException("Archive changed during read.");
            return bytes;
        }
    }
    static bool Equal(byte[] a,byte[] b){
        if(a==null||b==null)return a==b;
        return a.Length==b.Length&&a.SequenceEqual(b);
    }
    internal static bool ValidId(string id){
        Guid g;return id!=null&&Guid.TryParseExact(id,"N",out g)&&id==g.ToString("N")&&g!=Guid.Empty;
    }
    static bool Keys(Dictionary<string,object> obj,params string[] keys){
        return obj!=null&&obj.Count==keys.Length&&keys.All(obj.ContainsKey);
    }
    static bool ValidText(string value,int max){
        if(String.IsNullOrWhiteSpace(value)||value.Length>max)return false;
        for(int i=0;i<value.Length;i++){
            char ch=value[i];
            if(Char.IsControl(ch))return false;
            if(Char.IsHighSurrogate(ch)){if(i+1>=value.Length||!Char.IsLowSurrogate(value[++i]))return false;}
            else if(Char.IsLowSurrogate(ch))return false;
        }
        return true;
    }
    static bool ValidDate(string value){
        DateTimeOffset at;
        return value!=null&&value.Length<=40&&Regex.IsMatch(value,@"\A\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}(?:\.\d{1,7})?(?:Z|\+00:00)\z")&&
            DateTimeOffset.TryParse(value,CultureInfo.InvariantCulture,DateTimeStyles.None,out at)&&at.Offset==TimeSpan.Zero;
    }
    // JavaScriptSerializer silently keeps the last value for duplicate JSON
    // properties and accepts some non-JSON syntax. Validate strict JSON and
    // distinct decoded keys first, so a corrupt file is never "repaired" by
    // losing one of its conflicting records.
    static void White(string s,ref int i){
        while(i<s.Length&&(s[i]==' '||s[i]=='\t'||s[i]=='\r'||s[i]=='\n'))i++;
    }
    static bool Take(string s,ref int i,char c){
        if(i<s.Length&&s[i]==c){i++;return true;}return false;
    }
    static void Expect(string s,ref int i,char c){
        if(!Take(s,ref i,c))throw new InvalidDataException("Invalid archive JSON.");
    }
    static bool Digit(string s,int i){return i<s.Length&&s[i]>='0'&&s[i]<='9';}
    static int Hex(char c){
        if(c>='0'&&c<='9')return c-'0';
        if(c>='a'&&c<='f')return c-'a'+10;
        if(c>='A'&&c<='F')return c-'A'+10;
        throw new InvalidDataException("Invalid archive JSON escape.");
    }
    static string ScanString(string s,ref int i,bool decode){
        Expect(s,ref i,'"');
        var key=decode?new StringBuilder():null;
        while(i<s.Length){
            char c=s[i++];
            if(c=='"')return key==null?null:key.ToString();
            if(c<32)throw new InvalidDataException("Invalid archive JSON string.");
            if(c=='\\'){
                if(i>=s.Length)throw new InvalidDataException("Invalid archive JSON escape.");
                c=s[i++];
                switch(c){
                    case '"':case '\\':case '/':break;
                    case 'b':c='\b';break;case 'f':c='\f';break;
                    case 'n':c='\n';break;case 'r':c='\r';break;case 't':c='\t';break;
                    case 'u':
                        if(i+4>s.Length)throw new InvalidDataException("Short archive JSON escape.");
                        int v=0;for(int n=0;n<4;n++)v=v*16+Hex(s[i++]);c=(char)v;break;
                    default:throw new InvalidDataException("Invalid archive JSON escape.");
                }
            }
            if(key!=null){
                if(key.Length>=100)throw new InvalidDataException("Archive JSON key too long.");
                key.Append(c);
            }
        }
        throw new InvalidDataException("Unclosed archive JSON string.");
    }
    static void Literal(string s,ref int i,string value){
        if(i+value.Length>s.Length||String.CompareOrdinal(s,i,value,0,value.Length)!=0)
            throw new InvalidDataException("Invalid archive JSON literal.");
        i+=value.Length;
    }
    static void ScanValue(string s,ref int i,int depth){
        if(depth>16)throw new InvalidDataException("Archive JSON depth.");
        White(s,ref i);
        if(Take(s,ref i,'{')){
            var keys=new HashSet<string>(StringComparer.Ordinal);
            White(s,ref i);if(Take(s,ref i,'}'))return;
            do{
                White(s,ref i);string key=ScanString(s,ref i,true);
                if(!keys.Add(key))throw new InvalidDataException("Duplicate archive JSON key.");
                White(s,ref i);Expect(s,ref i,':');ScanValue(s,ref i,depth+1);
                White(s,ref i);if(Take(s,ref i,'}'))return;
                Expect(s,ref i,',');
            }while(true);
        }
        if(Take(s,ref i,'[')){
            White(s,ref i);if(Take(s,ref i,']'))return;
            do{
                ScanValue(s,ref i,depth+1);White(s,ref i);
                if(Take(s,ref i,']'))return;Expect(s,ref i,',');
            }while(true);
        }
        if(i>=s.Length)throw new InvalidDataException("Missing archive JSON value.");
        if(s[i]=='"'){ScanString(s,ref i,false);return;}
        if(s[i]=='t'){Literal(s,ref i,"true");return;}
        if(s[i]=='f'){Literal(s,ref i,"false");return;}
        if(s[i]=='n'){Literal(s,ref i,"null");return;}
        Take(s,ref i,'-');
        if(!Digit(s,i))throw new InvalidDataException("Invalid archive JSON value.");
        if(s[i]=='0')i++;
        else while(Digit(s,i))i++;
        if(Take(s,ref i,'.')){
            if(!Digit(s,i))throw new InvalidDataException("Invalid archive JSON number.");
            while(Digit(s,i))i++;
        }
        if(i<s.Length&&(s[i]=='e'||s[i]=='E')){
            i++;if(i<s.Length&&(s[i]=='+'||s[i]=='-'))i++;
            if(!Digit(s,i))throw new InvalidDataException("Invalid archive JSON exponent.");
            while(Digit(s,i))i++;
        }
    }
    static void StrictJson(string s){
        int i=0;ScanValue(s,ref i,0);White(s,ref i);
        if(i!=s.Length)throw new InvalidDataException("Trailing archive JSON content.");
    }
    TabStashDocument Parse(byte[] bytes){
        if(bytes==null||bytes.Length==0||bytes.Length>MaxBytes)throw new InvalidDataException("Archive bounds.");
        string raw=utf8.GetString(bytes);
        if(raw.Length>0&&raw[0]=='\uFEFF')raw=raw.Substring(1);
        StrictJson(raw);
        var root=json.DeserializeObject(raw) as Dictionary<string,object>;
        if(!Keys(root,"version","groups")||!(root["version"] is int)||(int)root["version"]!=1)
            throw new InvalidDataException("Unknown archive schema.");
        var groups=root["groups"] as object[];
        if(groups==null||groups.Length>MaxGroups)throw new InvalidDataException("Archive groups.");
        var ids=new HashSet<string>(StringComparer.Ordinal);
        int total=0;
        var result=new List<TabStashGroup>();
        foreach(var rawGroup in groups){
            var g=rawGroup as Dictionary<string,object>;
            if(!Keys(g,"id","createdAt","tabs"))throw new InvalidDataException("Invalid archive group.");
            string gid=g["id"] as string,created=g["createdAt"] as string;
            var tabs=g["tabs"] as object[];
            if(!ValidId(gid)||!ids.Add(gid)||!ValidDate(created)||tabs==null||tabs.Length==0||
                tabs.Length>MaxItems-total)throw new InvalidDataException("Invalid archive group.");
            var entries=new List<TabStashEntry>();
            foreach(var rawTab in tabs){
                var t=rawTab as Dictionary<string,object>;
                if(!Keys(t,"id","title","url","kind")||!(t["kind"] is int))
                    throw new InvalidDataException("Invalid archive item.");
                string id=t["id"] as string,title=t["title"] as string,url=t["url"] as string;
                int kind=(int)t["kind"];
                if(!ValidId(id)||!ids.Add(id)||!ValidText(title,MaxTitle)||!ValidText(url,MaxUrl)||
                   kind<0||kind>5||validUrl==null||!validUrl(kind,url))
                    throw new InvalidDataException("Invalid archive item.");
                entries.Add(new TabStashEntry{id=id,title=title,url=url,kind=kind});total++;
            }
            result.Add(new TabStashGroup{id=gid,createdAt=created,tabs=entries.ToArray()});
        }
        return new TabStashDocument{version=1,groups=result.ToArray()};
    }
    internal void Load(){
        Readable=false;
        try{
            CheckFolder();var bytes=ReadFile(path);
            // Missing primary with a previous generation is not an empty
            // archive: protect the recovery copy from accidental replacement.
            if(bytes==null&&CheckFile(backup,false).HasValue)return;
            var value=bytes==null?Empty():Parse(bytes);
            expected=bytes;Data=value;Readable=true;
        }catch{}
    }
    internal bool TrySave(TabStashDocument next){
        if(!Readable||next==null)return false;
        string staged=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        bool installed=false;
        try{
            byte[] bytes=utf8.GetBytes(json.Serialize(next));
            var verified=Parse(bytes);
            CheckFolder();
            var before=ReadFile(path);
            if(!Equal(before,expected)){Readable=false;return false;}
            if(before==null&&CheckFile(backup,false).HasValue){Readable=false;return false;}
            CheckFile(path,true);CheckFile(backup,true);
            Directory.CreateDirectory(folder);CheckFolder();
            using(var f=new FileStream(staged,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                f.Write(bytes,0,bytes.Length);f.Flush(true);
            }
            if(!Equal(ReadFile(staged),bytes))return false;
            // Check again immediately before publishing the same-directory
            // staging file. Never overwrite an unrecognized external edit.
            if(!Equal(ReadFile(path),expected)){Readable=false;return false;}
            CheckFile(path,true);CheckFile(backup,true);
            if(before==null){
                if(CheckFile(backup,false).HasValue){Readable=false;return false;}
                File.Move(staged,path);
            }else File.Replace(staged,path,backup);
            installed=true;
            if(!Equal(ReadFile(path),bytes)||
                before!=null&&!Equal(ReadFile(backup),before)){Readable=false;return false;}
            // Commit only after durable write, exact readback and previous
            // generation verification. A caller may close tabs only now.
            expected=bytes;Data=verified;return true;
        }catch{
            // If replacement unexpectedly changed disk state, preserve it and
            // refuse further writes. A failure is never a successful stash.
            try{if(installed||!Equal(ReadFile(path),expected))Readable=false;}catch{Readable=false;}
            return false;
        }finally{
            try{if(CheckFile(staged,true).HasValue)File.Delete(staged);}catch{}
        }
    }
}
