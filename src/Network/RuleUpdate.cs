using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
partial class Luma {
    // EasyList is data only. Accept unqualified DNS blocking rules, never
    // executable snippets, URL rewrites, cosmetic rules or remote regexes.
    class RuleSet {
        public long version;
        public HashSet<string> domains=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public bool Match(string host){
            if(host=="iwara.tv"||host.EndsWith(".iwara.tv",StringComparison.OrdinalIgnoreCase)||
               host=="cloudflare.com"||host.EndsWith(".cloudflare.com",StringComparison.OrdinalIgnoreCase))return false;
            while(host.Length>0){
                if(domains.Contains(host))return true;
                int i=host.IndexOf('.');
                if(i<0)return false;
                host=host.Substring(i+1);
            }
            return false;
        }
        static readonly Regex domain=new Regex(@"\A(?:[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?\.)+[a-z]{2,63}\z",RegexOptions.Compiled|RegexOptions.CultureInvariant);
        public static RuleSet Read(string text){
            if(text.Length<500000||text.Length>6000000||!text.StartsWith("[Adblock Plus ",StringComparison.Ordinal))
                throw new InvalidDataException();
            var set=new RuleSet();
            var header=text.Substring(0,512);
            if(!header.Contains("! Title: EasyList\n")&&!header.Contains("! Title: EasyList\r\n"))throw new InvalidDataException();
            var ver=Regex.Match(header,@"! Version: (\d{12})\b");
            if(!long.TryParse(ver.Groups[1].Value,out set.version))throw new InvalidDataException();
            var exempt=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using(var reader=new StringReader(text)){
                string line;
                while((line=reader.ReadLine())!=null){
                    if(line.Length>512)continue;
                    if(line.StartsWith("@@||",StringComparison.Ordinal)){
                        var match=Regex.Match(line,@"^@@\|\|([a-z0-9.-]+)");
                        if(match.Success)exempt.Add(match.Groups[1].Value);
                    }
                    if(line.Length<7||line.Length>256||line[0]!='|'||line[1]!='|'||line[line.Length-1]!='^')continue;
                    string name=line.Substring(2,line.Length-3);
                    if(domain.IsMatch(name))set.domains.Add(name);
                }
            }
            foreach(string host in exempt){
                string h=host;
                while(h.Contains(".")){set.domains.Remove(h);h=h.Substring(h.IndexOf('.')+1);}
            }
            if(!text.Substring(text.Length-2048).Contains("! *** easylist:")||
                set.domains.Count<15000||set.domains.Count>150000)throw new InvalidDataException();
            return set;
        }
    }
    RuleSet rules=new RuleSet();
    bool updating,writingRules;
    string ruleState=IlamaLanguage.T("内蔵フィルター");
    DateTime nextUpdate;
    readonly DispatcherTimer updateClock=new DispatcherTimer{Interval=TimeSpan.FromMinutes(5)};
    string RuleFile {get{return Path.Combine(folder,"easylist.txt");}}
    void RuleStatus(string text){
        ruleState=text;
        if(!closed)Post(new {filterState=text,filterBusy=updating});
    }
    string RuleLabel(){
        return rules.version==0?IlamaLanguage.T("内蔵フィルター"):IlamaLanguage.T("EasyList {0} 件 ・ {1}",rules.domains.Count.ToString("N0",IlamaLanguage.Culture),File.GetLastWriteTime(RuleFile).ToString(IlamaLanguage.Current=="ja"?"M/d HH:mm":"g",IlamaLanguage.Culture));
    }
    async Task LoadRules(){
        if(active.allowAds||active.noUpdates)return;
        try{
            var path=RuleFile;
            var loaded=await Task.Run(()=>{
                var file=new FileInfo(path);
                return file.Exists&&file.Length<=6000000?RuleSet.Read(File.ReadAllText(path)):null;
            });
            if(loaded!=null){
                rules=loaded;ruleState=RuleLabel();
                nextUpdate=File.GetLastWriteTimeUtc(path).AddDays(4);
                if(nextUpdate>DateTime.UtcNow.AddDays(4))nextUpdate=DateTime.MinValue;
            }
        }catch{ruleState=IlamaLanguage.T("保存データを再確認します");}
    }
    async void ScheduleRules(){
        if(active.allowAds||active.noUpdates)return;
        updateClock.Tick+=(o,e)=>CheckRules(false);
        updateClock.Start();
        await Task.Delay(9000);
        CheckRules(false);
    }
    void CheckRules(bool manual){
        if(closed||updating||active.allowAds||active.noUpdates)return;
        if(!manual&&(DateTime.UtcNow<nextUpdate||site.IsVisible||saving||pendingSave))return;
        updating=true;
        RuleStatus(IlamaLanguage.T("更新を確認中…"));
        Post(new {fetchRules=true});
    }
    async void ReceiveRules(string data){
        if(!updating||writingRules||closed)return;
        writingRules=true;
        try{
            string path=RuleFile;
            var old=rules;
            var next=await Task.Run(()=>SaveRules(path,data,old));
            rules=next;
            nextUpdate=DateTime.UtcNow.AddDays(4);
            ruleState=RuleLabel();
        }catch{
            nextUpdate=DateTime.UtcNow.AddHours(1);
            ruleState=rules.version==0?IlamaLanguage.T("更新できませんでした。内蔵版を使用中"):IlamaLanguage.T("更新できませんでした。前回のリストを使用中");
        }finally{
            updating=writingRules=false;RuleStatus(ruleState);
        }
    }
    static RuleSet SaveRules(string path,string raw,RuleSet old){
        var fresh=RuleSet.Read(raw);
        if(fresh.version<old.version||fresh.domains.Count<old.domains.Count*.75)throw new InvalidDataException();
        string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            File.WriteAllText(tmp,raw,new UTF8Encoding(false));
            if(File.Exists(path)){
                if(File.GetLastWriteTimeUtc(path)>DateTime.UtcNow.AddDays(-4)&&new FileInfo(path).Length<=6000000){
                    RuleSet disk=null;
                    try{disk=RuleSet.Read(File.ReadAllText(path));}catch(InvalidDataException){}
                    if(disk!=null&&disk.version>fresh.version)throw new InvalidDataException();
                }
                File.Replace(tmp,path,null);
            }else File.Move(tmp,path);
            return fresh;
        }finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
}
