using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Web.WebView2.Core;

// Explicit isolated fixture: real WebView2, the production tab and bridge
// operations, synthetic HTML only. No normal profile or external service.
partial class Luma {
    const string stashFixtureBase="https://luma.invalid/tab-stash-fixture/";
    const string stashFixtureA=stashFixtureBase+"a";
    static bool TabStashFixtureRequested {
        get{return IlamaLanguage.Isolated&&Environment.GetCommandLineArgs().Contains("--tab-stash-fixture");}
    }
    static bool IsTabStashFixtureAddress(string value){
        return TabStashFixtureRequested&&new[]{stashFixtureA,stashFixtureBase+"b",stashFixtureBase+"c",stashFixtureBase+"dirty",
            stashFixtureBase+"pending",stashFixtureBase+"loading",stashFixtureBase+"login",stashFixtureBase+"token?session=fixture-only"}.Contains(value,StringComparer.Ordinal);
    }
    static bool IsTabStashFixtureSafeAddress(string value){
        return TabStashFixtureRequested&&new[]{stashFixtureA,stashFixtureBase+"b",stashFixtureBase+"c",
            stashFixtureBase+"dirty",stashFixtureBase+"pending",stashFixtureBase+"loading"}.Contains(value,StringComparer.Ordinal);
    }
    // Test-only failure injection: simulate creation being refused for one
    // saved synthetic link. No production route or service is affected.
    static bool ShouldFailTabStashFixtureCreate(string value,bool lazy){
        return TabStashFixtureRequested&&lazy&&value==stashFixtureBase+"b"&&
            Environment.GetCommandLineArgs().Contains("--tab-stash-auto=restore-failure");
    }
    int stashFixtureBlocked,stashFixtureHeld,stashFixtureImmediateCount=-1;
    double stashFixtureElapsedMs=-1;
    string stashFixtureHold="";
    System.Threading.CancellationTokenSource stashFixtureCircle;
    void MeasureStashFixture(Action operation){
        var clock=System.Diagnostics.Stopwatch.StartNew();operation();
        stashFixtureElapsedMs=clock.Elapsed.TotalMilliseconds;stashFixtureImmediateCount=pages.Count;
    }
    void SetStashFixtureBusy(PageTab owner){
        running=saving=pendingSave=true;pendingTransferOwner=owner.View;
        stashFixtureCircle=new System.Threading.CancellationTokenSource();
        circleRuns["fixture"]=stashFixtureCircle;
        // Flag-only simulation: do not change the physical desktop's window
        // state or launch a download, converter, or real service operation.
        screen=owner.View;fullScreen=true;savedState=WindowState;savedBounds=Rect.Empty;
    }
    void ClearStashFixtureBusy(){
        pendingSave=saving=running=false;pendingTransferOwner=null;
        if(stashFixtureCircle!=null){
            circleRuns.Remove("fixture");stashFixtureCircle.Dispose();stashFixtureCircle=null;
        }
        screen=null;fullScreen=false;
    }
    string StashFixtureLog{get{return Path.Combine(folder,"tab-stash-fixture.jsonl");}}
    void ConfigureTabStashFixtureWindow(){
        if(!TabStashFixtureRequested)return;
        var args=Environment.GetCommandLineArgs();
        if(args.Contains("--overlay-noactivate")){ShowActivated=false;ShowInTaskbar=false;}
        var spec=args.FirstOrDefault(a=>a.StartsWith("--overlay-size=",StringComparison.Ordinal));
        if(spec!=null){
            int w,h;var d=spec.Substring("--overlay-size=".Length).Split('x');
            if(d.Length==2&&Int32.TryParse(d[0],out w)&&Int32.TryParse(d[1],out h)){
                Width=Math.Max(840,Math.Min(1920,w));Height=Math.Max(540,Math.Min(1440,h));
            }
        }
        if(args.Contains("--tab-secondary")){
            var monitors=System.Windows.Forms.Screen.AllScreens;
            var screen=monitors.Where(x=>!x.Primary).OrderByDescending(x=>(long)x.WorkingArea.Width*x.WorkingArea.Height).FirstOrDefault();
            if(screen!=null){
                var scale=Math.Max(.5,System.Windows.Forms.Screen.PrimaryScreen.Bounds.Width/SystemParameters.PrimaryScreenWidth);
                WindowStartupLocation=WindowStartupLocation.Manual;Left=(screen.WorkingArea.Left+16)/scale;Top=(screen.WorkingArea.Top+16)/scale;
            }
        }
    }
    static string StashFixtureHtml(string url){
        var uri=new Uri(url);
        var kind=uri.AbsolutePath.Substring(uri.AbsolutePath.LastIndexOf('/')+1);
        string title=kind=="a"?"Fixture A &lt;&amp;&gt; 架空 😀":
            kind=="b"?"Fixture B — 長い架空タイトル · 简体示例 · 繁體示例 · 한국어 예시 — "+new string('b',72):
            "Synthetic "+kind;
        string form=kind=="dirty"?"<label>Synthetic draft <input id='draft' type='text' value='initial'></label>":
            kind=="login"?"<form><label>Synthetic sign-in <input type='password' value=''></label></form>":"";
        return @"<!doctype html><html><head><meta charset='UTF-8'><link rel='icon' href='data:,'>
<title>"+title+@"</title><style>body{margin:0;background:#151720;color:#e0e5f1;font:18px sans-serif}
header{padding:18px 24px;background:#2c3446} main{padding:36px} input{font:inherit;padding:8px}</style></head>
<body><header>Offline tab stash fixture</header><main><h1>"+title+@"</h1><p>No external page, credentials or private user data.</p>"+form+@"
</main><script>if(document.getElementById('draft'))document.getElementById('draft').value='changed synthetic draft';window.fixtureLoaded=true;</script></body></html>";
    }
    async Task InitTabStashFixturePage(PageTab p){
        if(!TabStashFixtureRequested||!IsTabStashFixtureAddress(p.Address))throw new InvalidOperationException("Invalid stash fixture address.");
        var env=home.CoreWebView2.Environment;
        await p.View.EnsureCoreWebView2Async(env);
        if(closed||!pages.Contains(p))return;
        var w=p.View.CoreWebView2;
        w.Settings.IsWebMessageEnabled=false;w.Settings.AreHostObjectsAllowed=false;
        w.Settings.AreDefaultScriptDialogsEnabled=false;w.Settings.IsPasswordAutosaveEnabled=false;w.Settings.IsGeneralAutofillEnabled=false;
        w.NewWindowRequested+=(s,e)=>e.Handled=true;
        w.PermissionRequested+=(s,e)=>e.State=CoreWebView2PermissionState.Deny;
        w.DownloadStarting+=(s,e)=>e.Cancel=true;
        w.LaunchingExternalUriScheme+=(s,e)=>e.Cancel=true;
        w.NavigationStarting+=(s,e)=>{if(e.Uri!="about:blank"&&!IsTabStashFixtureAddress(e.Uri))e.Cancel=true;};
        w.AddWebResourceRequestedFilter("*",CoreWebView2WebResourceContext.All);
        w.WebResourceRequested+=async(s,e)=>{
            if(e.Request.Uri=="about:blank"||e.Request.Uri=="data:,")return;
            if(IsTabStashFixtureAddress(e.Request.Uri)){
                string requested=e.Request.Uri;
                if(stashFixtureHold==requested){
                    stashFixtureHeld++;var hold=e.GetDeferral();
                    try{
                        await Task.Delay(6000);
                        if(!closed&&pages.Contains(p))
                            e.Response=env.CreateWebResourceResponse(new MemoryStream(Encoding.UTF8.GetBytes(StashFixtureHtml(requested))),200,"OK","Content-Type: text/html; charset=UTF-8\r\nCache-Control: no-store");
                    }catch{}finally{try{hold.Complete();}catch{}}
                    return;
                }
                var bytes=Encoding.UTF8.GetBytes(StashFixtureHtml(requested));
                e.Response=env.CreateWebResourceResponse(new MemoryStream(bytes),200,"OK","Content-Type: text/html; charset=UTF-8\r\nCache-Control: no-store");
            }else{
                stashFixtureBlocked++;
                e.Response=env.CreateWebResourceResponse(new MemoryStream(new byte[0]),403,"Offline fixture","Content-Type: text/plain");
            }
        };
    }
    async Task<bool> StashWaitDom(CoreWebView2 w,string script){
        if(w==null)return false;
        for(int i=0;i<80&&!closed;i++){
            try{
                var op=w.ExecuteScriptAsync(script);
                if(await Task.WhenAny(op,Task.Delay(600))==op&&await op=="true")return true;
            }catch{}
            await Task.Delay(100);
        }
        return false;
    }
    async Task<bool> StashWaitLoaded(PageTab p){
        if(p==null)return false;
        for(int i=0;i<100&&!closed&&pages.Contains(p);i++){
            try{
                var core=p.View.CoreWebView2;
                if(core!=null){
                    var op=core.ExecuteScriptAsync("window.fixtureLoaded===true");
                    if(await Task.WhenAny(op,Task.Delay(600))==op&&await op=="true")return true;
                }
            }catch{}
            await Task.Delay(100);
        }
        return false;
    }
    async Task<PageTab> CreateStashFixturePage(string url,TabGroup group=null){
        var p=NewPage(OfficialTab,url,group);
        if(!await StashWaitLoaded(p))throw new InvalidOperationException("Fixture page failed to load.");
        await Task.Delay(80);
        return p;
    }
    static string FixtureFileHash(string path){
        try{if(!File.Exists(path))return "";using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(File.ReadAllBytes(path))).Replace("-","").ToLowerInvariant();}
        catch{return "unreadable";}
    }
    object FixtureSavedStash(){
        try{
            var path=Path.Combine(folder,"tab-stash.json");
            if(!File.Exists(path)||new FileInfo(path).Length>8*1024*1024)return null;
            return json.DeserializeObject(File.ReadAllText(path,Encoding.UTF8));
        }catch{return null;}
    }
    async Task<object> FixtureStashUi(){
        try{
            var w=home.CoreWebView2;if(w==null)return null;
            var op=w.ExecuteScriptAsync(@"(()=>{const root=document.getElementById('tabStash');return {shown:!!root&&!root.hidden&&getComputedStyle(root).display!=='none',
ready:root?root.dataset.ready:'',readable:root?root.dataset.readable:'',busy:root?root.dataset.busy:'',openBadges:root?root.querySelectorAll('.stashOpenBadge').length:0,confirmOpen:!!document.getElementById('stashConfirm')?.open,buttons:root?Array.from(root.querySelectorAll('[data-stash-action]')).map(b=>({action:b.dataset.stashAction,batch:b.dataset.batchId||'',item:b.dataset.itemId||'',disabled:b.disabled,text:b.textContent})):[],
text:root?root.innerText:'',summary:document.getElementById('stashSummary')?.textContent||'',openCount:document.getElementById('stashOpenCount')?.textContent||'',status:document.getElementById('stashStatus')?.textContent||'',
width:root?root.clientWidth:0,scrollWidth:root?root.scrollWidth:0,rows:root?Array.from(root.querySelectorAll('.stashRow')).map(r=>({batch:r.dataset.batchId,item:r.dataset.itemId,title:r.querySelector('.stashTitle')?.textContent||'',url:r.querySelector('.stashUrl')?.textContent||'',open:!!r.querySelector('.stashOpenBadge')})):[],focused:document.activeElement&&document.activeElement.id}})()");
            if(await Task.WhenAny(op,Task.Delay(900))!=op)return null;return json.DeserializeObject(await op);
        }catch{return null;}
    }
    async Task StashFixtureRecord(string stage,string error=null){
        try{
            UpdateLayout();
            var info=pages.Select(p=>{
                string actual="";try{if(p.View.CoreWebView2!=null)actual=p.View.CoreWebView2.Source;}catch{}
                return new {seq=p.Sequence,address=p.Address,actual,title=p.Label,group=p.Group==null?"":p.Group.Name,
                    ready=p.Ready==null?"none":p.Ready.Status.ToString(),visible=p.View.IsVisible&&p.View.Opacity>0&&(p.EagerHost==null||p.EagerHost.Opacity>0)};
            }).ToArray();
            var ui=await FixtureStashUi();
            var data=new{stage,language=IlamaLanguage.Current,error,blockedRequests=stashFixtureBlocked,busy=TabStashBusy,
                heldRequests=stashFixtureHeld,elapsedMillis=stashFixtureElapsedMs,immediateCount=stashFixtureImmediateCount,
                nativeLabel=groupMenu.Content==null?"":groupMenu.Content.ToString(),
                flags=new {saving,pendingSave,running,circleRuns=circleRuns.Count,circleCanceled=stashFixtureCircle!=null&&stashFixtureCircle.IsCancellationRequested,
                    screen=screen!=null,fullScreen,saveNotice},
                active=activePage==null?0:activePage.Sequence,count=pages.Count,order=OrderedPages().Select(p=>p.Sequence).ToArray(),pages=info,
                groupNames=groups.Select(g=>g.Name).ToArray(),savedGroupCount=savedSets.Count,recent=recentTabs.Count,home=home.IsVisible,
                deck=FixtureBounds(tabDeck),oldGroupSha=FixtureFileHash(SetsFile),stashSha=FixtureFileHash(Path.Combine(folder,"tab-stash.json")),
                backupSha=FixtureFileHash(Path.Combine(folder,"tab-stash.json.bak")),stash=FixtureSavedStash(),ui};
            File.AppendAllText(StashFixtureLog,json.Serialize(data)+Environment.NewLine,new UTF8Encoding(false));
        }catch{}
    }
    async Task WaitStashQuiet(){
        await Task.Delay(300);
        for(int i=0;i<160&&!closed&&TabStashBusy;i++)await Task.Delay(125);
        if(TabStashBusy)throw new InvalidOperationException("Stash operation did not finish.");
        await Task.Delay(250);
    }
    async Task ClickStashUi(string selector){
        var w=home.CoreWebView2;
        string find="document.querySelector("+json.Serialize(selector)+")";
        if(!await StashWaitDom(w,"!!("+find+")&&!"+find+".disabled"))throw new InvalidOperationException("Fixture control not available: "+selector);
        await w.ExecuteScriptAsync(find+".click()");
        await WaitStashQuiet();
    }
    async Task ShowStashFixtureList(){
        ShowSite(false);
        var w=home.CoreWebView2;
        if(!await StashWaitDom(w,"document.readyState==='complete'&&!!document.getElementById('stashNav')&&typeof document.getElementById('stashNav').onclick==='function'"))
            throw new InvalidOperationException("Fixture local UI not ready.");
        await ClickStashUi("#stashNav");
        if(!await StashWaitDom(w,"(()=>{const el=document.getElementById('tabStash');return !!el&&!el.hidden&&getComputedStyle(el).display!=='none'&&el.dataset.ready==='true'})()"))
            throw new InvalidOperationException("Stash list did not show.");
    }
    async Task RunTabStashFixture(CoreWebView2Environment env){
        if(!TabStashFixtureRequested)return;
        Title="ILAMA - synthetic tab stash fixture";actions.IsHitTestVisible=false;tabBar.IsHitTestVisible=false;ShowPart(splash,false);
        var args=Environment.GetCommandLineArgs();
        var modeArg=args.FirstOrDefault(a=>a.StartsWith("--tab-stash-auto=",StringComparison.Ordinal));
        string mode=modeArg==null?"":modeArg.Substring("--tab-stash-auto=".Length);
        try{
            PreviewKeyDown+=async(s,e)=>{if(e.Key==System.Windows.Input.Key.F9&&!closed){e.Handled=true;await StashFixtureRecord("manual");}};
            if(mode=="read"||mode=="delete"||mode=="restore-failure"||mode=="navigate-reopen"){
                await ShowStashFixtureList();await StashFixtureRecord("restart-list");
                if(mode=="navigate-reopen"){
                    await ClickStashUi("[data-stash-action='restore']");
                    var previous=activePage;
                    if(!await StashWaitLoaded(previous))throw new InvalidOperationException("First restoration failed.");
                    await StashFixtureRecord("navigate-first");
                    previous.View.CoreWebView2.Navigate(stashFixtureBase+"c");
                    if(!await StashWaitDom(previous.View.CoreWebView2,"window.fixtureLoaded===true&&location.pathname==='/tab-stash-fixture/c'"))
                        throw new InvalidOperationException("Synthetic different destination failed.");
                    await Task.Delay(150);
                    await ShowStashFixtureList();await StashFixtureRecord("navigate-away");
                    await ClickStashUi("[data-stash-action='restore']");
                    if(activePage==previous||!await StashWaitLoaded(activePage))throw new InvalidOperationException("Moved tab was incorrectly reused.");
                    await StashFixtureRecord("navigate-reopen");
                }
                if(mode=="restore-failure"){
                    await ClickStashUi("[data-stash-action='restoreBatch']");
                    await StashFixtureRecord("restore-failure");
                    await ShowStashFixtureList();await StashFixtureRecord("restore-failure-list");
                }
                if(mode=="delete"){
                    await ClickStashUi("[data-stash-action='restore']");
                    await StashFixtureRecord("delete-open-one");
                    await ShowStashFixtureList();
                    await ClickStashUi("[data-stash-action='delete']");
                    // Confirmation control IDs are set by the local UI.
                    await ClickStashUi("#stashConfirmCancel");await StashFixtureRecord("delete-cancel");
                    await ClickStashUi("[data-stash-action='delete']");
                    await ClickStashUi("#stashConfirmDelete");await StashFixtureRecord("delete-one");
                    await ClickStashUi("[data-stash-action='deleteBatch']");
                    await ClickStashUi("#stashConfirmDelete");await StashFixtureRecord("delete-batch");
                }
                await StashFixtureRecord("done");Close();return;
            }
            var legacy=new TabGroup{Name="Fixture named group",Color=1};groups.Add(legacy);
            var first=await CreateStashFixturePage(stashFixtureBase+"a",legacy);
            var second=await CreateStashFixturePage(stashFixtureBase+"a");
            await CreateStashFixturePage(stashFixtureBase+"b",legacy);
            await CreateStashFixturePage(stashFixtureBase+"dirty",legacy);
            await CreateStashFixturePage(stashFixtureBase+"login");
            await CreateStashFixturePage(stashFixtureBase+"token?session=fixture-only");
            NewPage(OfficialTab,stashFixtureBase+"pending",null,lazy:true);
            ActivatePage(first);await Task.Delay(350);await StashFixtureRecord("ready");
            if(mode=="")return; // Manual synthetic tests, F9 records state.
            if(mode=="loading"||mode=="unsafe-loading"){
                // Keep a known synthetic destination in flight with a real
                // WebView resource deferral, then invoke the normal action
                // without a navigation-completion or DOM-readiness wait.
                stashFixtureHold=mode=="loading"?stashFixtureBase+"loading":stashFixtureBase+"token?session=fixture-only";
                first.View.CoreWebView2.Navigate(stashFixtureHold);
                for(int i=0;i<40&&stashFixtureHeld==0;i++)await Task.Delay(25);
                if(stashFixtureHeld==0)throw new InvalidOperationException("Synthetic navigation was not in flight.");
                await StashFixtureRecord("loading-ready");
                MeasureStashFixture(()=>StashTabs(first));await WaitStashQuiet();
                await StashFixtureRecord("loading-stashed");await StashFixtureRecord("done");Close();return;
            }
            if(mode=="busy"||mode=="failure-busy"||mode=="unrelated-busy"){
                SetStashFixtureBusy(first);
                await StashFixtureRecord(mode=="unrelated-busy"?"unrelated-ready":"busy-ready");
                MeasureStashFixture(()=>{if(mode=="unrelated-busy")StashTabs(second);else StashTabs();});
                await WaitStashQuiet();
                await StashFixtureRecord(mode=="busy"?"busy-stashed":mode=="failure-busy"?"busy-failure":"unrelated-stashed");
                ClearStashFixtureBusy();await StashFixtureRecord("done");Close();return;
            }
            if(mode=="empty"){
                MeasureStashFixture(()=>StashTabs());await WaitStashQuiet();await StashFixtureRecord("empty-stashed");
                MeasureStashFixture(()=>StashTabs());await WaitStashQuiet();await StashFixtureRecord("empty-repeat");
                await StashFixtureRecord("done");Close();return;
            }
            if(mode=="failure"){
                groupMenu.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,groupMenu));await WaitStashQuiet();
                await StashFixtureRecord("save-failed");await StashFixtureRecord("done");Close();return;
            }
            if(mode=="current"){
                // Invoke the exact individual-action method without a physical menu click.
                StashTabs(first);await WaitStashQuiet();await StashFixtureRecord("stash-current");
                groupMenu.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,groupMenu));await WaitStashQuiet();
                await StashFixtureRecord("stash-rest");
                if(tabStash.Data.groups.Length!=2)throw new InvalidOperationException("Expected two independently saved lists.");
                string older=tabStash.Data.groups[1].id,newer=tabStash.Data.groups[0].id;
                await ShowStashFixtureList();
                await ClickStashUi("[data-stash-action='restoreBatch'][data-batch-id='"+older+"']");
                if(!await StashWaitLoaded(activePage))throw new InvalidOperationException("Older list did not restore.");
                await ShowStashFixtureList();await StashFixtureRecord("stash-restore-block");
                await ClickStashUi("[data-stash-action='restoreBatch'][data-batch-id='"+newer+"']");
                if(!await StashWaitLoaded(activePage))throw new InvalidOperationException("Newer list did not restore.");
                await ShowStashFixtureList();await StashFixtureRecord("stash-restore-both");
                await StashFixtureRecord("done");Close();return;
            }
            if(mode=="home"){
                await ShowStashFixtureList();await StashFixtureRecord("list-only");
                await home.CoreWebView2.ExecuteScriptAsync("(()=>{const b=document.getElementById('stashAll');b.click();b.click()})()");
                await WaitStashQuiet();await StashFixtureRecord("stashed-home");
                await StashFixtureRecord("done");Close();return;
            }
            if(mode!="flow")throw new ArgumentException("Unknown synthetic stash mode.");
            await ShowStashFixtureList();await StashFixtureRecord("list-only");
            ActivatePage(first);await Task.Delay(300);
            if(!groupMenu.IsEnabled)throw new InvalidOperationException("Native stash action disabled.");
            groupMenu.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,groupMenu));await WaitStashQuiet();
            await StashFixtureRecord("stashed");
            await ShowStashFixtureList();
            await ClickStashUi("[data-stash-action='restore']");
            if(activePage==null||!await StashWaitLoaded(activePage))throw new InvalidOperationException("Restored tab failed to load.");
            var restored=activePage;await StashFixtureRecord("restore-one");
            await ShowStashFixtureList();await StashFixtureRecord("restore-one-list");
            await ClickStashUi("[data-stash-action='restore']");
            await StashFixtureRecord("restore-repeat");
            await ShowStashFixtureList();await ClickStashUi("[data-stash-action='restoreBatch']");
            await StashFixtureRecord("restore-all");
            await ShowStashFixtureList();await StashFixtureRecord("restore-all-list");
            ClosePage(restored);await WaitStashQuiet();await StashFixtureRecord("close-restored");
            await StashFixtureRecord("done");Close();
        }catch(Exception ex){ClearStashFixtureBusy();StashFixtureFailure(ex,modeArg!=null);}
    }
    async void StashFixtureFailure(Exception ex,bool finish){
        await StashFixtureRecord("error",ex.GetType().Name+": "+ex.Message);
        if(finish&&!closed)Close();
    }
}
