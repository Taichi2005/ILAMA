using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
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
        public string Source="";
    }
    readonly ConditionalWeakTable<PageTab,StashNavigation> stashNavigation=new ConditionalWeakTable<PageTab,StashNavigation>();
    void TrackTabStashNavigation(PageTab page,CoreWebView2 w){
        var state=stashNavigation.GetValue(page,p=>new StashNavigation());
        state.Core=w;state.Started=state.Ready=state.Finished=state.EverLoaded=false;state.Source="";state.Revision++;
        w.NavigationStarting+=(s,e)=>{
            if(state.Core!=w)return;
            state.Started=true;state.Id=e.NavigationId;state.Ready=false;state.Finished=false;
            state.Source="";state.Revision++;
        };
        w.SourceChanged+=(s,e)=>{
            if(state.Core!=w)return;
            state.Revision++;
            if(e.IsNewDocument){state.Ready=false;state.Source="";}
            else if(state.Ready)state.Source=w.Source;
            TabStashTabsChanged();
        };
        w.NavigationCompleted+=(s,e)=>{
            if(state.Core!=w||!state.Started||state.Id!=e.NavigationId)return;
            state.Revision++;state.Finished=true;state.Ready=e.IsSuccess&&e.HttpStatusCode<400;
            state.EverLoaded|=state.Ready;
            state.Source=state.Ready?w.Source:"";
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
        if(tabStashBusy){EmitTabStash(home.IsVisible,IlamaLanguage.T("退避処理が進行中です。"));return;}
        if(activePage!=null)ShowSite(false);
        EmitTabStash(true,tabStash.Readable?"":IlamaLanguage.T("退避一覧を読み込めませんでした。既存の保存内容は変更していません。"),!tabStash.Readable);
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
    bool StashOperationProtected(){
        return closed||saving||pendingSave||screen!=null||fullScreen||running||circleRuns.Count>0;
    }
    sealed class StashCandidate {
        public PageTab Page;
        public WebView2CompositionControl View;
        public CoreWebView2 Core;
        public StashNavigation Navigation;
        public long Revision,LastActive;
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
        if(closed||p==null||!pages.Contains(p)||p.View==null||p.Ready==null||
            p.Ready.Status!=TaskStatus.RanToCompletion||p.BackgroundError||p.Nav.Loading||
            p.Nav.Resolving||p.Nav.PendingAge||p.Pending!=""||p.Nav.BlockedHint!=""||
            p==activePage&&p.Kind==OfficialTab&&awaitingConfirmation)return null;
        try{
            var w=p.View.CoreWebView2;StashNavigation state;
            if(w==null||w.IsSuspended||!stashNavigation.TryGetValue(p,out state)||state.Core!=w||!state.Ready)return null;
            string url=w.Source;
            if(state.Source!=url||!TabStashSafeUrl(p.Kind,url))return null;
            if(p.Kind==4&&(p.Nav.Current!=Place.Work||p.Nav.Committed!=Place.Work||
               p.Nav.Age||p.Nav.PendingAge||p.Nav.Club!=""||p.Nav.ConfirmedClub!=""||p.Address!=url))return null;
            return new StashCandidate{Page=p,View=p.View,Core=w,Navigation=state,Revision=state.Revision,
                LastActive=p.LastActive,Url=url,Title=StashTitle(w.DocumentTitle,url)};
        }catch{return null;}
    }
    bool StillStashTarget(StashCandidate item){
        var now=StashTarget(item.Page);
        return now!=null&&now.View==item.View&&now.Core==item.Core&&
            now.Navigation==item.Navigation&&now.Revision==item.Revision&&
            now.LastActive==item.LastActive&&now.Url==item.Url;
    }
    // Only return a boolean from the document. No form values, markup, text,
    // page snapshots, cookies or state are read into the application or saved.
    // Uncertain/unsupported documents are left open instead of guessed safe.
    const string stashDirty=@"(()=>{
      try {
        const dirty=(root,depth)=>{
          if(depth>6||!root||typeof root.querySelectorAll!=='function')return true;
          if(root.nodeType===9&&(root.readyState!=='complete'||root.defaultView?.onbeforeunload))return true;
          if(root.querySelector('input[type=password],input[type=file]'))return true;
          if(Array.from(root.querySelectorAll('[contenteditable]')).some(e=>e.isContentEditable))return true;
          for(const d of root.querySelectorAll('dialog[open],[aria-modal=true]')){
            if(d.getClientRects().length&&getComputedStyle(d).visibility!=='hidden')return true;
          }
          for(const e of root.querySelectorAll('input,textarea')){
            const type=(e.type||'').toLowerCase();
            if(['hidden','button','submit','reset','image'].includes(type))continue;
            if(type==='checkbox'||type==='radio'){if(e.checked!==e.defaultChecked)return true;}
            else if(e.value!==e.defaultValue)return true;
          }
          for(const s of root.querySelectorAll('select')){
            const options=Array.from(s.options);
            if(s.multiple){if(options.some(o=>o.selected!==o.defaultSelected))return true;}
            else {
              let index=options.map(o=>o.defaultSelected).lastIndexOf(true);
              if(index<0)index=options.findIndex(o=>!o.disabled&&!o.parentElement?.disabled);
              if(s.selectedIndex!==index)return true;
            }
          }
          for(const f of root.querySelectorAll('iframe,frame')){
            const r=f.getBoundingClientRect();
            if(r.width<2||r.height<2||getComputedStyle(f).visibility==='hidden')continue;
            // Visible cross-origin forms cannot be checked: leave the tab open.
            if(!f.contentDocument||dirty(f.contentDocument,depth+1))return true;
          }
          const nodes=root.querySelectorAll('*');if(nodes.length>20000)return true;
          for(const e of nodes)if(e.shadowRoot&&dirty(e.shadowRoot,depth+1))return true;
          return false;
        };
        return dirty(document,0);
      } catch(_) {return true;}
    })()";
    static void ObserveStashFault(Task operation){
        operation.ContinueWith(t=>{var ignored=t.Exception;},TaskContinuationOptions.OnlyOnFaulted);
    }
    async Task<bool> CleanStashDocument(StashCandidate item){
        if(!StillStashTarget(item))return false;
        try{
            var operation=item.Core.ExecuteScriptAsync(stashDirty);
            if(await Task.WhenAny(operation,Task.Delay(800))!=operation){
                ObserveStashFault(operation);
                return false;
            }
            return await operation=="false"&&StillStashTarget(item);
        }catch{return false;}
    }
    async void StashTabs(PageTab only=null){
        if(closed||!TabStashFixtureOrNormal)return;
        LoadTabStash();
        if(tabStashBusy){StashResult(IlamaLanguage.T("退避処理が進行中です。"));return;}
        if(!tabStash.Readable){StashResult(IlamaLanguage.T("退避一覧を読み込めませんでした。既存の保存内容は変更していません。"),true);return;}
        if(StashOperationProtected()){StashResult(IlamaLanguage.T("処理が終了してからタブを退避してください。"),true);return;}
        var requested=only==null?OrderedPages().ToArray():pages.Contains(only)?new[]{only}:new PageTab[0];
        if(requested.Length==0){StashResult(IlamaLanguage.T("退避できる開いているタブがありません。"),false,true);return;}
        string result="";bool failed=false,show=false;
        tabStashBusy=true;
        try{
            PaintTabsWithoutReveal();EmitTabStash(false);
            var timer=Stopwatch.StartNew();
            var prelim=new List<StashCandidate>();
            // Bound work and leave uninspectable/suspended/loading tabs open.
            // Navigation and activity versions protect against changes while
            // asynchronous WebView calls yield to the user.
            foreach(var p in requested){
                if(StashOperationProtected()||timer.ElapsedMilliseconds>10000)break;
                var item=StashTarget(p);
                if(item!=null&&await CleanStashDocument(item))prelim.Add(item);
            }
            var checkedItems=new List<StashCandidate>();
            // Recheck the currently selected document last, immediately before
            // the synchronous transaction. No await occurs after final checks.
            foreach(var item in prelim.OrderBy(x=>x.Page==activePage?1:0)){
                if(StashOperationProtected()||timer.ElapsedMilliseconds>16000)break;
                if(await CleanStashDocument(item))checkedItems.Add(item);
            }
            if(closed)return;
            if(StashOperationProtected()){
                result=IlamaLanguage.T("処理が終了してからタブを退避してください。");failed=true;return;
            }
            var accepted=checkedItems.Where(StillStashTarget).OrderBy(x=>Array.IndexOf(requested,x.Page)).ToList();
            if(accepted.Count==0){
                result=IlamaLanguage.T("安全に退避できるタブがありません。対象外のタブはそのまま残しました。");return;
            }
            int excluded=requested.Count(p=>pages.Contains(p))-accepted.Count;
            var batch=new TabStashGroup{id=Guid.NewGuid().ToString("N"),
                createdAt=DateTime.UtcNow.ToString("o",CultureInfo.InvariantCulture),
                tabs=accepted.Select(x=>new TabStashEntry{id=Guid.NewGuid().ToString("N"),title=x.Title,url=x.Url,kind=x.Page.Kind}).ToArray()};
            var next=new TabStashDocument{version=1,groups=new[]{batch}.Concat(tabStash.Data.groups).ToArray()};
            // Commit before closing even one renderer. Failure always leaves
            // every requested live tab untouched.
            if(!tabStash.TrySave(next)){
                result=IlamaLanguage.T("退避一覧を保存できませんでした。タブは閉じていません。");failed=true;return;
            }
            for(int i=0;i<accepted.Count;i++)tabStashOpen[batch.tabs[i].id]=accepted[i].Page;
            var selected=activePage;
            foreach(var item in accepted.OrderBy(x=>x.Page==selected?1:0)){
                try{if(pages.Contains(item.Page))ClosePageForStash(item.Page);}catch{}
            }
            int left=accepted.Count(x=>pages.Contains(x.Page));
            show=activePage==null;
            if(left>0){
                result=IlamaLanguage.T("タブ {0} 件を保存しましたが、一部を閉じられませんでした。退避一覧は保持しています。",accepted.Count);failed=true;
            }else result=excluded>0?IlamaLanguage.T("タブ {0} 件を退避しました。対象外の {1} 件はそのまま残しました。",accepted.Count,excluded):
                IlamaLanguage.T("タブ {0} 件を退避しました。",accepted.Count);
        }catch{
            // The archived copy, if committed, is never discarded on failure.
            if(result==""){result=IlamaLanguage.T("退避一覧を更新できませんでした。以前の保存内容は保持しています。");failed=true;}
        }finally{
            tabStashBusy=false;
            if(!closed){PaintTabsWithoutReveal();StashResult(result,failed,show);}
        }
    }
    TabStashGroup FindStashGroup(string id){
        return TabStashStore.ValidId(id)?tabStash.Data.groups.FirstOrDefault(g=>g.id==id):null;
    }
    void RestoreStash(string groupId,string itemId=null){
        var group=FindStashGroup(groupId);
        var items=group==null?new TabStashEntry[0]:itemId==null?group.tabs:group.tabs.Where(t=>t.id==itemId).ToArray();
        if(items.Length==0){StashResult(IlamaLanguage.T("この退避項目は見つかりませんでした。"),true,true);return;}
        if(StashOperationProtected()){StashResult(IlamaLanguage.T("タブを開けませんでした。退避一覧は保持しています。"),true,true);return;}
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
        string message=failed>0?(first==null?IlamaLanguage.T("タブを開けませんでした。退避一覧は保持しています。"):
            IlamaLanguage.T("タブ {0} 件を開きました。{1} 件は開けませんでした。退避一覧は保持しています。",opened,failed)):
            opened==0?IlamaLanguage.T("復元済みのタブを選択しました。退避一覧は保持しています。"):
            IlamaLanguage.T("タブ {0} 件を開きました。退避一覧は保持しています。",opened);
        // Unlike a session export, ILAMA's tabs need not survive a restart.
        // Restoring a copy never consumes the persistent archive.
        EmitTabStash(first==null,message,failed>0);
    }
    void DeleteStash(string groupId,string itemId=null){
        var group=FindStashGroup(groupId);
        var removed=group==null?new TabStashEntry[0]:itemId==null?group.tabs:group.tabs.Where(t=>t.id==itemId).ToArray();
        if(removed.Length==0){StashResult(IlamaLanguage.T("この退避項目は見つかりませんでした。"),true,true);return;}
        var ids=new HashSet<string>(removed.Select(t=>t.id),StringComparer.Ordinal);
        var next=new TabStashDocument{version=1,groups=tabStash.Data.groups.Select(g=>g==group?
            new TabStashGroup{id=g.id,createdAt=g.createdAt,tabs=g.tabs.Where(t=>!ids.Contains(t.id)).ToArray()}:g)
            .Where(g=>g.tabs.Length>0).ToArray()};
        if(tabStash.TrySave(next)){
            foreach(var id in ids)tabStashOpen.Remove(id);
            EmitTabStash(true,IlamaLanguage.T("退避一覧から {0} 件を削除しました。開いているタブは残っています。",removed.Length));
        }else EmitTabStash(true,IlamaLanguage.T("退避一覧を更新できませんでした。以前の保存内容は保持しています。"),true);
    }
    bool HandleTabStashCommand(string cmd){
        if(!cmd.StartsWith("tabStash:",StringComparison.Ordinal))return false;
        if(closed||cmd.Length>128)return true;
        LoadTabStash();
        if(cmd=="tabStash:list"){ShowTabStash();return true;}
        if(!TabStashFixtureOrNormal)return true;
        if(tabStashBusy){StashResult(IlamaLanguage.T("退避処理が進行中です。"));return true;}
        if(!tabStash.Readable){
            StashResult(IlamaLanguage.T("退避一覧を読み込めませんでした。既存の保存内容は変更していません。"),true,true);return true;
        }
        if(cmd=="tabStash:stashAll")StashTabs();
        else if(cmd=="tabStash:stashCurrent"){
            if(activePage!=null)StashTabs(activePage);
            else StashResult(IlamaLanguage.T("退避できる開いているタブがありません。"),false,true);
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
