using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;

// An explicit isolated test mode: actual WebView2 context menus and real tab
// initialization, with only these synthetic HTTPS documents served in memory.
partial class Luma {
    const string focusFixtureBase="https://luma.invalid/focus-fixture/";
    const string focusFixtureSource=focusFixtureBase+"source";
    static bool NewTabFocusFixtureRequested {
        get {return IlamaLanguage.Isolated&&Environment.GetCommandLineArgs().Contains("--new-tab-focus-fixture");}
    }
    static bool IsNewTabFocusFixtureAddress(string address) {
        return NewTabFocusFixtureRequested&&new[]{focusFixtureSource,focusFixtureBase+"a",focusFixtureBase+"b",
            focusFixtureBase+"c",focusFixtureBase+"blank",focusFixtureBase+"popup"}.Contains(address,StringComparer.Ordinal);
    }
    readonly DispatcherTimer focusFixtureTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(500)};
    int focusFixtureBlocked,focusFixtureMenus,focusFixtureWindows,focusFixtureCustom;
    bool focusFixtureRecording;
    string focusFixturePrevious="";
    string FocusFixtureLog {get{return Path.Combine(folder,"new-tab-focus-fixture.jsonl");}}
    void ConfigureNewTabFocusFixtureWindow(){
        if(!NewTabFocusFixtureRequested)return;
        var args=Environment.GetCommandLineArgs();
        if(args.Contains("--overlay-noactivate")){ShowActivated=false;ShowInTaskbar=false;}
        var value=args.FirstOrDefault(a=>a.StartsWith("--overlay-size=",StringComparison.Ordinal));
        if(value!=null){
            var dims=value.Substring("--overlay-size=".Length).Split('x');int w,h;
            if(dims.Length==2&&Int32.TryParse(dims[0],out w)&&Int32.TryParse(dims[1],out h)){
                Width=Math.Max(840,Math.Min(1920,w));Height=Math.Max(540,Math.Min(1440,h));
            }
        }
        if(args.Contains("--tab-secondary")){
            var monitors=System.Windows.Forms.Screen.AllScreens;
            var monitor=monitors.Where(s=>!s.Primary).OrderByDescending(s=>(long)s.WorkingArea.Width*s.WorkingArea.Height).FirstOrDefault();
            if(monitor!=null){
                var scale=Math.Max(.5,System.Windows.Forms.Screen.PrimaryScreen.Bounds.Width/SystemParameters.PrimaryScreenWidth);
                WindowStartupLocation=WindowStartupLocation.Manual;Left=(monitor.WorkingArea.Left+16)/scale;Top=(monitor.WorkingArea.Top+16)/scale;
            }
        }
    }
    static string FocusFixtureHtml(string url){
        string tag=url.Substring(focusFixtureBase.Length);
        string start=@"<!doctype html><html><head><meta charset='UTF-8'><link rel='icon' href='data:,'>
<style>html{color-scheme:light}body{margin:0;background:#f7f7fa;color:#20232d;font:18px sans-serif}
header{position:sticky;top:0;background:#fff;padding:18px 24px;border-bottom:1px solid #aeb5c4;z-index:1}
main{padding:24px 30px}a,button{display:inline-block;margin:10px 10px 10px 0;padding:12px;background:#e1eaff;color:#173c75;border:1px solid #8aa9e0;border-radius:6px;font:inherit}
button:focus,a:focus{outline:3px solid #457bd9}</style><title>Synthetic focus fixture - "+tag+@"</title></head><body><header>Offline synthetic document — "+tag+@"</header>";
        if(tag!="source")return start+@"<main><h1 id='destination'>Loaded: "+tag+@"</h1><p>This page contains only fabricated test data.</p></main><script>window.fixtureLoaded=true;</script></body></html>";
        return start+@"<main><p>Right-click the test links and choose the native open-in-new-window action.</p><div style='height:420px'></div>
<section id='fixture-links'><a id='link-a' href='/focus-fixture/a'>Fixture link A</a><a id='link-b' href='/focus-fixture/b'>Fixture link B</a><a id='link-c' href='/focus-fixture/c'>Fixture link C</a>
<br><a id='target-blank' href='/focus-fixture/blank' target='_blank'>Ordinary target=_blank</a><button id='popup' onclick=""window.open('/focus-fixture/popup','_blank')"">User popup</button>
<a id='denied' href='https://outside.invalid/blocked' target='_blank'>Denied destination</a></section><div style='height:1000px'></div></main>
<script>window.fixtureLoaded=true;window.addEventListener('load',()=>{window.scrollTo(0,420);document.getElementById('link-a').focus({preventScroll:true});});</script></body></html>";
    }
    void FocusFixtureEvent(string stage,object data){
        if(closed)return;
        try {File.AppendAllText(FocusFixtureLog,json.Serialize(new{stage,language=IlamaLanguage.Current,enabled=FocusNewTabFromContextMenu,
            active=activePage==null?0:activePage.Sequence,count=pages.Count,blockedRequests=focusFixtureBlocked,
            menus=focusFixtureMenus,windows=focusFixtureWindows,custom=focusFixtureCustom,data})+Environment.NewLine,Encoding.UTF8);}
        catch {}
    }
    void OpenFocusFixtureLink(PageTab source,string dest,bool background){
        if(closed||!NewTabFocusFixtureRequested||activePage!=source||!pages.Contains(source)||!IsNewTabFocusFixtureAddress(dest))return;
        if(background){focusFixtureCustom++;FocusFixtureEvent("context-background",new{url=dest,source=source.Sequence});}
        NewPage(OfficialTab,dest,source.Group,background:background);
    }
    async Task InitNewTabFocusFixturePage(PageTab p){
        if(!NewTabFocusFixtureRequested||!IsNewTabFocusFixtureAddress(p.Address))throw new InvalidOperationException("Invalid isolated fixture page.");
        var env=home.CoreWebView2.Environment;
        await p.View.EnsureCoreWebView2Async(env);
        if(closed||!pages.Contains(p))return;
        var w=p.View.CoreWebView2;
        w.Settings.IsWebMessageEnabled=false;w.Settings.AreHostObjectsAllowed=false;
        w.Settings.AreDefaultScriptDialogsEnabled=false;w.Settings.IsPasswordAutosaveEnabled=false;w.Settings.IsGeneralAutofillEnabled=false;
        w.Settings.AreDefaultContextMenusEnabled=true;
        w.PermissionRequested+=(s,e)=>e.State=CoreWebView2PermissionState.Deny;
        w.DownloadStarting+=(s,e)=>e.Cancel=true;
        w.LaunchingExternalUriScheme+=(s,e)=>e.Cancel=true;
        w.NavigationStarting+=(s,e)=>{if(e.Uri!="about:blank"&&!IsNewTabFocusFixtureAddress(e.Uri)){e.Cancel=true;FocusFixtureEvent("denied-navigation",new{url=e.Uri});}};
        w.AddWebResourceRequestedFilter("*",CoreWebView2WebResourceContext.All);
        w.WebResourceRequested+=(s,e)=>{
            if(e.Request.Uri=="about:blank"||e.Request.Uri=="data:,")return;
            if(IsNewTabFocusFixtureAddress(e.Request.Uri)){
                var bytes=Encoding.UTF8.GetBytes(FocusFixtureHtml(e.Request.Uri));
                e.Response=env.CreateWebResourceResponse(new MemoryStream(bytes),200,"OK","Content-Type: text/html; charset=UTF-8\r\nCache-Control: no-store");
            }else{
                focusFixtureBlocked++;
                e.Response=env.CreateWebResourceResponse(new MemoryStream(new byte[0]),403,"Offline fixture","Content-Type: text/plain");
            }
        };
        w.NewWindowRequested+=(s,e)=>{
            e.Handled=true;focusFixtureWindows++;
            var url=e.Uri;var from=w.Source;
            bool allowed=e.IsUserInitiated&&activePage==p&&IsNewTabFocusFixtureAddress(url);
            FocusFixtureEvent("new-window",new{url,user=e.IsUserInitiated,allowed,source=p.Sequence});
            if(allowed)Dispatcher.BeginInvoke(new Action(()=>{if(!closed&&activePage==p&&w.Source==from)OpenFocusFixtureLink(p,url,false);}));
        };
        string originalMenuLabel=null;
        w.ContextMenuRequested+=(s,e)=>{
            var original=e.MenuItems.FirstOrDefault(x=>x.Name=="openLinkInNewWindow");
            originalMenuLabel=original==null?null:original.Label;
            focusFixtureMenus++;
            var target=e.ContextMenuTarget;string link=target.HasLinkUri?target.LinkUri:"";
            FocusFixtureEvent("context-menu",new{link,kind=target.Kind.ToString(),source=p.Sequence,
                items=e.MenuItems.Select(x=>x.Name).ToArray()});
        };
        AttachLinkMenu(w,()=>activePage==p?p:null,IsNewTabFocusFixtureAddress,OpenFocusFixtureLink);
        // In this opt-in test mode the actual WebView2 context event is raised
        // by synthesized CDP mouse input. Choose its actual command via the
        // documented host selection API, without showing a system menu.
        if(Environment.GetCommandLineArgs().Contains("--new-tab-focus-menu-auto")){
            w.ContextMenuRequested+=(s,e)=>{
                var selected=e.MenuItems.FirstOrDefault(x=>originalMenuLabel!=null&&x.Label==originalMenuLabel&&
                    x.IsEnabled&&x.Kind==CoreWebView2ContextMenuItemKind.Command);
                e.Handled=true;
                if(selected==null||FocusNewTabFromContextMenu!=(selected.Name=="openLinkInNewWindow")){
                    FocusFixtureEvent("menu-auto-error",new{reason="Expected menu command not available"});
                    return;
                }
                e.SelectedCommandId=selected.CommandId;
                FocusFixtureEvent("menu-auto-selection",new{name=selected.Name,label=selected.Label,source=p.Sequence});
            };
        }
        w.NavigationCompleted+=(s,e)=>FocusFixtureEvent("navigation-complete",new{url=w.Source,success=e.IsSuccess,source=p.Sequence});
    }
    async Task<object> FocusFixtureDom(PageTab p){
        try{
            var core=p.View.CoreWebView2;if(core==null)return null;
            var op=core.ExecuteScriptAsync(@"(()=>({loaded:window.fixtureLoaded===true,title:document.title,scroll:window.scrollY,
active:document.activeElement&&document.activeElement.id,focused:document.hasFocus(),visibility:document.visibilityState,
links:Array.from(document.querySelectorAll('#fixture-links a,#fixture-links button')).map(a=>{const r=a.getBoundingClientRect();return {id:a.id,x:r.x,y:r.y,w:r.width,h:r.height}})}))()");
            if(await Task.WhenAny(op,Task.Delay(900))!=op)return null;
            return json.DeserializeObject(await op);
        }catch{return null;}
    }
    static double FocusFixtureOpacity(UIElement view){
        double result=1;
        DependencyObject current=view;
        while(current!=null){
            var element=current as UIElement;if(element!=null)result*=element.Opacity;
            if(!(current is Visual)&&!(current is System.Windows.Media.Media3D.Visual3D))break;
            current=VisualTreeHelper.GetParent(current);
        }
        return result;
    }
    async Task FocusFixtureRecord(string stage){
        if(closed||focusFixtureRecording)return;focusFixtureRecording=true;
        try{
            UpdateLayout();var snapshot=pages.ToArray();var list=new List<object>();
            foreach(var p in snapshot){
                if(closed||!pages.Contains(p))continue;
                var core=p.View.CoreWebView2;
                var dom=await FocusFixtureDom(p);
                if(closed||!pages.Contains(p))continue;
                list.Add(new{sequence=p.Sequence,address=p.Address,actual=core==null?"":core.Source,
                    ready=p.Ready==null?"none":p.Ready.Status.ToString(),visible=p.View.IsVisible&&FocusFixtureOpacity(p.View)>.001,
                    layoutVisible=p.View.IsVisible,opacity=FocusFixtureOpacity(p.View),hitTest=p.View.IsHitTestVisible,focusable=p.View.Focusable,
                    eagerHosted=p.EagerHost!=null,host=p.EagerHost==null?null:FixtureBounds(p.EagerHost),
                    hostOpacity=p.EagerHost==null?1:p.EagerHost.Opacity,hostZ=p.EagerHost==null?0:Panel.GetZIndex(p.EagerHost),
                    hostClip=p.EagerHost!=null&&p.EagerHost.ClipToBounds,hostHit=p.EagerHost==null||p.EagerHost.IsHitTestVisible,
                    muted=core==null||core.IsMuted,focused=p.View.IsKeyboardFocusWithin,
                    group=p.Group==null?"":p.Group.Name,view=FixtureBounds(p.View),dom});
            }
            if(closed)return;
            var value=new{order=pages.Select(p=>p.Sequence).ToArray(),pages=list,rootWidth=rootView.ActualWidth,rootHeight=rootView.ActualHeight,
                scrollOffset=tabScroll.HorizontalOffset,tabDeck=FixtureBounds(tabDeck),chrome=FixtureBounds(chromeHost),homeVisible=home.IsVisible,
                focus=Keyboard.FocusedElement==null?"":Keyboard.FocusedElement.GetType().Name};
            var signature=json.Serialize(value)+"|"+FocusNewTabFromContextMenu+"|"+(activePage==null?0:activePage.Sequence);
            if(stage!="changed"||signature!=focusFixturePrevious){focusFixturePrevious=signature;FocusFixtureEvent(stage,value);}
        }catch(Exception ex){FocusFixtureEvent("record-error",new{error=ex.GetType().Name});}
        finally{focusFixtureRecording=false;}
    }
    async Task<bool> WaitFocusFixture(PageTab page){
        for(int attempt=0;attempt<80&&!closed&&pages.Contains(page);attempt++){
            try{
                if(page.View.CoreWebView2!=null){
                    var operation=page.View.CoreWebView2.ExecuteScriptAsync("window.fixtureLoaded===true");
                    if(await Task.WhenAny(operation,Task.Delay(800))==operation&&await operation=="true")return true;
                }
            }catch{}
            await Task.Delay(125);
        }
        return false;
    }
    async Task<bool> WaitFocusScript(CoreWebView2 w,string script){
        for(int attempt=0;attempt<80&&!closed;attempt++){
            try{
                var operation=w.ExecuteScriptAsync(script);
                if(await Task.WhenAny(operation,Task.Delay(800))==operation&&await operation=="true")return true;
            }catch{}
            await Task.Delay(100);
        }
        return false;
    }
    async Task RunFocusSettingsAuto(string action){
        // Click the real local WebView UI, so JavaScript, bridge and on-disk
        // persistence are exercised rather than a surrogate settings object.
        var w=home.CoreWebView2;
        ShowPart(home,true);
        if(action!="read"&&action!="on"&&action!="off")throw new ArgumentException("Invalid synthetic settings action.");
        if(!await WaitFocusScript(w,"document.readyState==='complete'&&!!document.getElementById('options')&&!!document.getElementById('focusNewTabs')&&typeof document.getElementById('options').onclick==='function'&&typeof readFocusNewTabs==='function'"))throw new InvalidOperationException("Settings UI did not load.");
        await w.ExecuteScriptAsync("document.getElementById('options').click()");
        if(!await WaitFocusScript(w,"!document.getElementById('focusNewTabs').disabled"))throw new InvalidOperationException("Setting read did not complete.");
        var stateScript="(()=>{const c=document.getElementById('focusNewTabs');return {checked:c.checked,disabled:c.disabled,status:document.getElementById('focusNewTabsStatus').textContent}})()";
        FocusFixtureEvent("settings-read",json.DeserializeObject(await w.ExecuteScriptAsync(stateScript)));
        if(action!="read"){
            bool requested=action=="on";
            if(requested!=FocusNewTabFromContextMenu)await w.ExecuteScriptAsync("document.getElementById('focusNewTabs').click()");
            if(!await WaitFocusScript(w,"(()=>{const c=document.getElementById('focusNewTabs');return !c.disabled&&c.checked==="+(requested?"true":"false")+"})()"))
                throw new InvalidOperationException("Setting save did not complete.");
            var prefPath=Path.Combine(folder,"new-tab-focus.txt");
            if(FocusNewTabFromContextMenu!=requested||!File.Exists(prefPath)||File.ReadAllText(prefPath)!=(requested?"on":"off"))
                throw new InvalidOperationException("Real bridge preference did not persist.");
            FocusFixtureEvent("settings-saved",json.DeserializeObject(await w.ExecuteScriptAsync(stateScript)));
        }
        FocusFixtureEvent("settings-done",new{action});Close();
    }
    async Task FocusFixtureMouse(PageTab p,string id,string button){
        var w=p.View.CoreWebView2;
        var position=json.Deserialize<double[]>(await w.ExecuteScriptAsync("(()=>{const a=document.getElementById("+json.Serialize(id)+");const r=a.getBoundingClientRect();return [r.x+r.width/2,r.y+r.height/2]})()"));
        if(position==null||position.Length!=2)throw new InvalidOperationException("Fixture link coordinates unavailable.");
        int mask=button=="right"?2:1;
        await w.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",json.Serialize(new{type="mousePressed",x=position[0],y=position[1],button,buttons=mask,clickCount=1}));
        await w.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",json.Serialize(new{type="mouseReleased",x=position[0],y=position[1],button,buttons=0,clickCount=1}));
    }
    async Task<PageTab> WaitFocusNewPage(int prior){
        for(int i=0;i<100&&!closed;i++){
            if(pages.Count>prior){var p=pages.Last();if(await WaitFocusFixture(p))return p;return null;}
            await Task.Delay(100);
        }
        return null;
    }
    async Task RunFocusMenuAuto(PageTab origin){
        bool enabled=FocusNewTabFromContextMenu;
        await FocusFixtureMouse(origin,"link-a","right");
        var a=await WaitFocusNewPage(1);
        if(a==null||a.Address!=focusFixtureBase+"a"||activePage!=(enabled?a:origin))throw new InvalidOperationException("Selected context command did not open expected tab.");
        await FocusFixtureRecord("menu-auto-result");
        ActivatePage(origin);await Task.Delay(350);
        await FocusFixtureMouse(origin,"target-blank","left");
        var b=await WaitFocusNewPage(2);
        if(b==null||b.Address!=focusFixtureBase+"blank"||activePage!=b)throw new InvalidOperationException("Ordinary target blank did not retain foreground behavior.");
        await FocusFixtureRecord("menu-auto-ordinary");
        ActivatePage(origin);await Task.Delay(350);
        await FocusFixtureMouse(origin,"denied","left");await Task.Delay(500);
        if(pages.Count!=3||activePage!=origin)throw new InvalidOperationException("Denied link changed tab or selection.");
        await FocusFixtureRecord("menu-auto-denied");
        await FocusFixtureRecord("done");Close();
    }
    async Task RunNewTabFocusFixture(CoreWebView2Environment env){
        if(!NewTabFocusFixtureRequested)return;
        Title="ILAMA - synthetic new tab focus fixture";
        actions.IsHitTestVisible=false;tabBar.IsHitTestVisible=false;ShowPart(splash,false);
        try{
            var args=Environment.GetCommandLineArgs();
            var settings=args.FirstOrDefault(a=>a.StartsWith("--new-tab-focus-settings-auto=",StringComparison.Ordinal));
            if(settings!=null){await RunFocusSettingsAuto(settings.Substring("--new-tab-focus-settings-auto=".Length));return;}
            var group=args.Contains("--new-tab-focus-group")?new TabGroup{Name="Fixture group",Color=1}:null;
            if(group!=null)groups.Add(group);
            var origin=NewPage(OfficialTab,focusFixtureSource,group);
            if(origin==null||!await WaitFocusFixture(origin))throw new InvalidOperationException("Fixture origin did not load.");
            await Task.Delay(350);
            PreviewKeyDown+=(s,e)=>{if(e.Key==Key.F9&&!closed){e.Handled=true;var ignored=FocusFixtureRecord("manual");}};
            focusFixtureTimer.Tick+=async(s,e)=>await FocusFixtureRecord("changed");
            Closed+=(s,e)=>focusFixtureTimer.Stop();
            bool menuAutomatic=args.Contains("--new-tab-focus-menu-auto");
            bool races=args.Contains("--new-tab-focus-races");
            bool automatic=args.Contains("--new-tab-focus-auto")||races;
            await FocusFixtureRecord("ready");if(!automatic&&!menuAutomatic)focusFixtureTimer.Start();
            if(menuAutomatic){await RunFocusMenuAuto(origin);return;}
            if(automatic){
                // This is a shared creation/activation test, not a native menu click.
                var a=NewPage(OfficialTab,focusFixtureBase+"a",origin.Group,background:true);
                if(a==null||!await WaitFocusFixture(a))throw new InvalidOperationException("Background fixture did not load.");
                await FocusFixtureRecord("auto-background");
                var b=NewPage(OfficialTab,focusFixtureBase+"b",origin.Group,background:true);
                if(b==null||!await WaitFocusFixture(b))throw new InvalidOperationException("Second background fixture did not load.");
                await FocusFixtureRecord("auto-second");
                ClosePage(b);await FocusFixtureRecord("auto-close-background");
                ActivatePage(a);await Task.Delay(500);await FocusFixtureRecord("auto-select");
                ClosePage(a);await Task.Delay(500);await FocusFixtureRecord("auto-close-selected");
                if(races){
                    var closing=NewPage(OfficialTab,focusFixtureBase+"c",origin.Group,background:true);
                    if(closing==null)throw new InvalidOperationException("Early close tab was not created.");
                    ClosePage(closing);await Task.Delay(350);await FocusFixtureRecord("race-close");
                    var selecting=NewPage(OfficialTab,focusFixtureBase+"c",origin.Group,background:true);
                    if(selecting==null)throw new InvalidOperationException("Early select tab was not created.");
                    ActivatePage(selecting);
                    if(!await WaitFocusFixture(selecting)||activePage!=selecting)throw new InvalidOperationException("Early select failed.");
                    await Task.Delay(250);await FocusFixtureRecord("race-select");
                    ClosePage(selecting);await Task.Delay(500);await FocusFixtureRecord("race-finish");
                }
                focusFixtureTimer.Stop();await Task.Delay(300);await FocusFixtureRecord("done");Close();
            }
        }catch(Exception ex){
            FocusFixtureEvent("error",new{error=ex.GetType().Name,message=ex.Message});
            if(Environment.GetCommandLineArgs().Any(a=>a=="--new-tab-focus-auto"||a=="--new-tab-focus-races"||a=="--new-tab-focus-menu-auto"||a.StartsWith("--new-tab-focus-settings-auto=",StringComparison.Ordinal)))Close();
        }
    }
}
