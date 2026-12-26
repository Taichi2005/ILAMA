using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

// A one-click URL/title archive, not a browser-session export. Never fall
// back from an unsafe current URL to an old work URL or a site's home page.
partial class Luma {
    TabStashStore tabStash;
    bool tabStashBusy;
    bool TabStashBusy {get{return tabStashBusy;}}
    string tabStashMessage="",tabStashSignature="";
    bool tabStashError;
    readonly Dictionary<string,PageTab> tabStashOpen=new Dictionary<string,PageTab>(StringComparer.Ordinal);
    sealed class StashNavigation {
        public CoreWebView2 Core;
        public ulong Id;
        public long Revision;
        public bool Started,Ready,Finished,EverLoaded;
        public string Source="",Requested="";
    }
    readonly ConditionalWeakTable<PageTab,StashNavigation> stashNavigation=new ConditionalWeakTable<PageTab,StashNavigation>();
    void TrackTabStashNavigation(PageTab page,CoreWebView2 w){
        var state=stashNavigation.GetValue(page,p=>new StashNavigation());
        state.Core=w;state.Started=state.Ready=state.Finished=state.EverLoaded=false;state.Source=state.Requested="";state.Revision++;
        w.NavigationStarting+=(s,e)=>{
            if(state.Core!=w)return;
            state.Revision++;
            // ObservePage registers after the normal URL policy. A denied
            // navigation is not a new page to save; never archive its URL.
            if(e.Cancel){
                if(state.Started&&state.Id==e.NavigationId){state.Finished=true;state.Requested="";}
                return;
            }
            state.Started=true;state.Id=e.NavigationId;state.Ready=false;state.Finished=false;
            state.Requested=e.Uri;
        };
        w.SourceChanged+=(s,e)=>{
            if(state.Core!=w)return;
            state.Revision++;
            if(e.IsNewDocument)state.Ready=false;
            if(!BlankStashAddress(w.Source))state.Source=w.Source;
            TabStashTabsChanged();
        };
        w.NavigationCompleted+=(s,e)=>{
            if(state.Core!=w||!state.Started||state.Id!=e.NavigationId)return;
            state.Revision++;state.Finished=true;state.Ready=e.IsSuccess&&e.HttpStatusCode<400;
            state.EverLoaded|=state.Ready;
            if(!BlankStashAddress(w.Source))state.Source=w.Source;
            state.Requested="";
            TabStashTabsChanged();
        };
    }
    static bool TabStashSafeUrl(int kind,string address){
        if(TabStashFixtureRequested&&kind==OfficialTab&&IsTabStashFixtureSafeAddress(address))return true;
        Uri u;
        if(String.IsNullOrEmpty(address)||address.Length>TabStashStore.MaxUrl||kind<0||kind>OfficialTab||
            !WebPage(address,out u)||u.AbsoluteUri!=address||u.Fragment!=""||LinkKind(address)!=kind||Bookmark(address)!=address)return false;
        if(kind==4&&!KnownPage(address))return false; // not account/club/home/redirect
        try{
            string path=u.AbsolutePath,query=u.Query;
            for(int n=0;n<2;n++){
                path=Uri.UnescapeDataString(path);query=Uri.UnescapeDataString(query);
                if(path.Any(Char.IsControl)||query.Any(Char.IsControl)||path.Contains("\\")||
                   Regex.IsMatch(path,@"(?i)(?:^|[/_.-])(?:log[-_]?in|log[-_]?out|sign[-_]?(?:in|out|up)|register|session|sessions|oauth|oauth2|auth|authentication|callback|account|password|reset|verify|verification|payment|checkout|confirm|consent|two[-_]?factor|token|age[-_]?confirmation)(?:[/_.-]|$)")||
                   Regex.IsMatch(query,@"(?i)(?:^|[?&;])(?:access[-_]?token|refresh[-_]?token|token|auth|authorization|session(?:id)?|password|passwd|secret|api[-_]?key|credential|oauth|code|signature|sig|redirect(?:_uri)?|callback)\s*="))
                    return false;
            }
        }catch{return false;}
        return true;
    }
    static bool BlankStashAddress(string address){
        return String.IsNullOrWhiteSpace(address)||address=="about:blank";
    }
    static string SelectInstantStashAddress(int kind,string initial,string current,string requested,string lastKnown){
        // Prefer the known in-flight navigation destination. If the current
        // document or destination is a meaningful unsafe address, leave that
        // tab open rather than pretending its previous/home URL was saved.
        if(!BlankStashAddress(current)&&!TabStashSafeUrl(kind,current))return "";
        if(!BlankStashAddress(requested))return TabStashSafeUrl(kind,requested)?requested:"";
        if(!BlankStashAddress(current))return current;
        if(!BlankStashAddress(lastKnown))return TabStashSafeUrl(kind,lastKnown)?lastKnown:"";
        // A freshly created lazy/initializing page has no document yet.
        return TabStashSafeUrl(kind,initial)?initial:"";
    }
    bool TabStashFixtureOrNormal {get{return !IlamaLanguage.Isolated||TabStashFixtureRequested;}}
    void LoadTabStash(){
        if(tabStash==null)tabStash=new TabStashStore(folder,TabStashSafeUrl);
    }
    bool CorrespondsToStash(PageTab p,string url){
        if(p==null||p.View==null||!pages.Contains(p)||String.IsNullOrEmpty(url))return false;
        try{
            // A restored lazy entry has not navigated yet. Once a renderer
            // actually navigates elsewhere (including a redirect or failure),
            // it no longer represents this saved item and may be reopened.
            if(p.Ready==null)return p.LastActive==0&&p.Address==url&&p.View.CoreWebView2==null;
            if(p.Ready.IsFaulted||p.Ready.IsCanceled||p.BackgroundError)return false;
            var w=p.View.CoreWebView2;
            StashNavigation state;bool tracked=stashNavigation.TryGetValue(p,out state)&&state.Core==w;
            if(tracked&&state.Finished&&!state.Ready)return false;
            string actual=w==null?"":w.Source;
            if(String.IsNullOrEmpty(actual)||actual=="about:blank")
                return p.Address==url&&(!tracked||!state.EverLoaded);
            return actual==url;
        }catch{return false;}
    }
    PageTab OpenStashTab(string id,string url=null){
        PageTab p;
        if(tabStashOpen.TryGetValue(id,out p)){
            if(url==null){
                var entry=tabStash.Data.groups.SelectMany(g=>g.tabs).FirstOrDefault(t=>t.id==id);
                url=entry==null?null:entry.url;
            }
            if(CorrespondsToStash(p,url))return p;
            tabStashOpen.Remove(id);
        }
        return null;
    }
    void PruneStashTabs(){
        foreach(var key in tabStashOpen.Keys.ToArray())OpenStashTab(key);
    }
    string StashSignature(){
        PruneStashTabs();
        return pages.Count+"|"+String.Join(",",tabStashOpen.Keys.OrderBy(k=>k,StringComparer.Ordinal));
    }
    void EmitTabStash(bool show,string message=null,bool error=false){
        if(closed)return;
        LoadTabStash();
        if(message!=null){tabStashMessage=message;tabStashError=error;}
        var groups=tabStash.Data.groups.Select(g=>new {id=g.id,createdAt=g.createdAt,
            tabs=g.tabs.Select(t=>new{id=t.id,title=t.title,url=t.url,kind=t.kind,open=OpenStashTab(t.id,t.url)!=null}).ToArray()}).ToArray();
        tabStashSignature=StashSignature();
        try{
            if(home.CoreWebView2!=null)Post(new {tabStashState=true,groups,readable=tabStash.Readable,
                busy=tabStashBusy,show,openCount=pages.Count,message=tabStashMessage,error=tabStashError});
        }catch(InvalidOperationException){}catch(System.Runtime.InteropServices.COMException){}
    }
    void TabStashTabsChanged(){
        if(closed||tabStash==null||tabStashBusy||!TabStashFixtureOrNormal)return;
        string signature=StashSignature();
        if(home.IsVisible&&tabStashSignature!=signature)EmitTabStash(false);
    }
    void ShowTabStash(){
        if(closed)return;
        LoadTabStash();
        if(tabStashBusy){EmitTabStash(home.IsVisible,IlamaLanguage.T("タブをまとめています。"));return;}
        if(activePage!=null)ShowSite(false);
        EmitTabStash(true,tabStash.Readable?"":IlamaLanguage.T("まとめたタブの履歴を読み込めませんでした。既存の保存内容は変更していません。"),!tabStash.Readable);
    }
    void StashResult(string message,bool error=false,bool allowShow=false){
        bool show=allowShow&&activePage==null;
        EmitTabStash(show,message,error);
        // Do not replace an excluded/blocked source tab with the library.
        // Its existing native status is the only notification in that case.
        if(activePage!=null&&!show)try{
            if(activePage.Kind==OfficialTab)status.Text=message;
            else if(tabIndex>=0)TabHint(message);
        }catch(InvalidOperationException){}catch(System.Runtime.InteropServices.COMException){}
    }
    sealed class StashCandidate {
        public PageTab Page;
        public string Url,Title;
    }
    static string StashTitle(string value,string url){
        value=String.IsNullOrWhiteSpace(value)?new Uri(url).Host:value;
        value=new string(value.Select(c=>Char.IsControl(c)?' ':c).ToArray()).Trim();
        if(value.Length>TabStashStore.MaxTitle)value=value.Substring(0,TabStashStore.MaxTitle);
        var clean=new System.Text.StringBuilder();
        for(int i=0;i<value.Length;i++){
            char c=value[i];
            if(Char.IsHighSurrogate(c)){
                if(i+1<value.Length&&Char.IsLowSurrogate(value[i+1])){clean.Append(c);clean.Append(value[++i]);}
            }else if(!Char.IsLowSurrogate(c))clean.Append(c);
        }
        return clean.Length==0?new Uri(url).Host:clean.ToString();
    }
    StashCandidate StashTarget(PageTab p){
        if(closed||p==null||!pages.Contains(p)||p.View==null)return null;
        string actual="",title="",requested="",known="";
        try{
            var w=p.View.CoreWebView2;
            StashNavigation state;
            if(stashNavigation.TryGetValue(p,out state)&&(w==null||state.Core==w)){
                requested=state.Started&&!state.Finished?state.Requested:"";
                known=state.Source;
            }
            if(w!=null){
                actual=w.Source;
                try{title=w.DocumentTitle;}catch{}
            }
        }catch{}
        string url=SelectInstantStashAddress(p.Kind,p.Address,actual,requested,known);
        if(url=="")return null;
        // A title from the outgoing document does not identify a newly
        // requested destination. Use the known tab title or destination host.
        return new StashCandidate{Page=p,Url=url,Title=StashTitle(url==actual&&!String.IsNullOrWhiteSpace(title)?title:url==p.Address?p.Title:"",url)};
    }
    void StashTabs(PageTab only=null){
        if(closed||!TabStashFixtureOrNormal)return;
        LoadTabStash();
        if(tabStashBusy){StashResult(IlamaLanguage.T("タブをまとめています。"));return;}
        if(!tabStash.Readable){StashResult(IlamaLanguage.T("まとめたタブの履歴を読み込めませんでした。既存の保存内容は変更していません。"),true);return;}
        var requested=only==null?OrderedPages().ToArray():pages.Contains(only)?new[]{only}:new PageTab[0];
        if(requested.Length==0){StashResult(IlamaLanguage.T("まとめられる開いているタブがありません。"),false,true);return;}
        string result="";bool failed=false,show=false,committed=false;
        tabStashBusy=true;
        try{
            // No DOM probe, navigation wait, media/sync gate or activation.
            // Snapshot only already-known safe addresses on the dispatcher.
            var accepted=requested.Select(StashTarget).Where(x=>x!=null).ToList();
            if(accepted.Count==0){
                result=IlamaLanguage.T("まとめられるタブがありません。対象外のタブはそのまま残しました。");return;
            }
            int excluded=requested.Count(p=>pages.Contains(p))-accepted.Count;
            var batch=new TabStashGroup{id=Guid.NewGuid().ToString("N"),
                createdAt=DateTime.UtcNow.ToString("o",CultureInfo.InvariantCulture),
                tabs=accepted.Select(x=>new TabStashEntry{id=Guid.NewGuid().ToString("N"),title=x.Title,url=x.Url,kind=x.Page.Kind}).ToArray()};
            var next=new TabStashDocument{version=1,groups=new[]{batch}.Concat(tabStash.Data.groups).ToArray()};
            // Atomic persistence is the only prerequisite to closing eligible
            // tabs. A failed write leaves the same active view and all tabs.
            if(!tabStash.TrySave(next)){
                result=IlamaLanguage.T("まとめたタブの履歴を保存できませんでした。タブは閉じていません。");failed=true;return;
            }
            committed=true;
            for(int i=0;i<accepted.Count;i++)tabStashOpen[batch.tabs[i].id]=accepted[i].Page;
            var selected=activePage;
            foreach(var item in accepted.OrderBy(x=>x.Page==selected?1:0)){
                try{if(pages.Contains(item.Page))ClosePageForStash(item.Page);}catch{}
            }
            int left=accepted.Count(x=>pages.Contains(x.Page));
            // One click on the batch action leads to the saved-tabs page.
            // Ineligible authentication/unsafe tabs are parked, not closed.
            // Individual non-selected actions leave the current view alone.
            if(only==null&&(activePage!=null||!home.IsVisible||screen!=null||fullScreen))ShowSite(false);
            show=activePage==null;
            if(left>0){
                result=IlamaLanguage.T("タブ {0} 件を保存しましたが、一部を閉じられませんでした。まとめたタブの履歴は保持しています。",accepted.Count);failed=true;
            }else result=excluded>0?IlamaLanguage.T("タブ {0} 件をまとめました。対象外の {1} 件はそのまま残しました。",accepted.Count,excluded):
                IlamaLanguage.T("タブ {0} 件をまとめました。",accepted.Count);
        }catch{
            // Once committed, the archive remains even if a view cannot close.
            if(result==""){result=IlamaLanguage.T("まとめたタブの履歴を更新できませんでした。以前の保存内容は保持しています。");failed=true;}
        }finally{
            tabStashBusy=false;
            if(!closed){if(committed)PaintTabsWithoutReveal();StashResult(result,failed,show);}
        }
    }
    TabStashGroup FindStashGroup(string id){
        return TabStashStore.ValidId(id)?tabStash.Data.groups.FirstOrDefault(g=>g.id==id):null;
    }
    void RestoreStash(string groupId,string itemId=null){
        var group=FindStashGroup(groupId);
        var items=group==null?new TabStashEntry[0]:itemId==null?group.tabs:group.tabs.Where(t=>t.id==itemId).ToArray();
        if(items.Length==0){StashResult(IlamaLanguage.T("この保存項目は見つかりませんでした。"),true,true);return;}
        tabStashBusy=true;
        int opened=0,failed=0;PageTab first=null;
        try{
            foreach(var t in items){
                var p=OpenStashTab(t.id,t.url);
                if(p==null){
                    try{if(TabStashSafeUrl(t.kind,t.url))p=NewPage(t.kind,t.url,null,null,"",null,true);}
                    catch{}
                    if(p==null){failed++;continue;}
                    tabStashOpen[t.id]=p;opened++;
                }
                if(first==null)first=p;
            }
            if(first!=null)ActivatePage(first);
        }finally{tabStashBusy=false;PaintTabsWithoutReveal();}
        string message=failed>0?(first==null?IlamaLanguage.T("タブを開けませんでした。まとめたタブの履歴は保持しています。"):
            IlamaLanguage.T("タブ {0} 件を開きました。{1} 件は開けませんでした。まとめたタブの履歴は保持しています。",opened,failed)):
            opened==0?IlamaLanguage.T("復元済みのタブを選択しました。まとめたタブの履歴は保持しています。"):
            IlamaLanguage.T("タブ {0} 件を開きました。まとめたタブの履歴は保持しています。",opened);
        // Unlike a session export, ILAMA's tabs need not survive a restart.
        // Restoring a copy never consumes the persistent archive.
        EmitTabStash(first==null,message,failed>0);
    }
    void DeleteStash(string groupId,string itemId=null){
        var group=FindStashGroup(groupId);
        var removed=group==null?new TabStashEntry[0]:itemId==null?group.tabs:group.tabs.Where(t=>t.id==itemId).ToArray();
        if(removed.Length==0){StashResult(IlamaLanguage.T("この保存項目は見つかりませんでした。"),true,true);return;}
        var ids=new HashSet<string>(removed.Select(t=>t.id),StringComparer.Ordinal);
        var next=new TabStashDocument{version=1,groups=tabStash.Data.groups.Select(g=>g==group?
            new TabStashGroup{id=g.id,createdAt=g.createdAt,tabs=g.tabs.Where(t=>!ids.Contains(t.id)).ToArray()}:g)
            .Where(g=>g.tabs.Length>0).ToArray()};
        if(tabStash.TrySave(next)){
            foreach(var id in ids)tabStashOpen.Remove(id);
            EmitTabStash(true,IlamaLanguage.T("まとめたタブの履歴から {0} 件を削除しました。開いているタブは残っています。",removed.Length));
        }else EmitTabStash(true,IlamaLanguage.T("まとめたタブの履歴を更新できませんでした。以前の保存内容は保持しています。"),true);
    }
    bool HandleTabStashCommand(string cmd){
        if(!cmd.StartsWith("tabStash:",StringComparison.Ordinal))return false;
        if(closed||cmd.Length>128)return true;
        LoadTabStash();
        if(cmd=="tabStash:list"){ShowTabStash();return true;}
        if(!TabStashFixtureOrNormal)return true;
        if(tabStashBusy){StashResult(IlamaLanguage.T("タブをまとめています。"));return true;}
        if(!tabStash.Readable){
            StashResult(IlamaLanguage.T("まとめたタブの履歴を読み込めませんでした。既存の保存内容は変更していません。"),true,true);return true;
        }
        if(cmd=="tabStash:stashAll")StashTabs();
        else if(cmd=="tabStash:stashCurrent"){
            if(activePage!=null)StashTabs(activePage);
            else StashResult(IlamaLanguage.T("まとめられる開いているタブがありません。"),false,true);
        }else{
            var part=cmd.Split(':');
            if(part.Length==4&&TabStashStore.ValidId(part[2])&&TabStashStore.ValidId(part[3])){
                if(part[1]=="restore")RestoreStash(part[2],part[3]);
                else if(part[1]=="delete")DeleteStash(part[2],part[3]);
            }else if(part.Length==3&&TabStashStore.ValidId(part[2])){
                if(part[1]=="restoreBatch")RestoreStash(part[2]);
                else if(part[1]=="deleteBatch")DeleteStash(part[2]);
            }
        }
        return true;
    }
}
