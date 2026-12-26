using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

// Opt-in, network-denied fixture. It can recreate the former transparent
// chrome only inside the separate --i18n-test profile, never on normal startup.
partial class Luma {
    static bool OverlayFixtureRequested {
        get { return IlamaLanguage.Isolated && Environment.GetCommandLineArgs().Contains("--overlay-fixture"); }
    }
    void ConfigureOverlayFixtureWindow(){
        if(!OverlayFixtureRequested)return;
        var args=Environment.GetCommandLineArgs();
        if(args.Contains("--overlay-noactivate")){ShowActivated=false;ShowInTaskbar=false;}
        var value=args.FirstOrDefault(a=>a.StartsWith("--overlay-size=",StringComparison.Ordinal));
        if(value!=null){
            var dims=value.Substring("--overlay-size=".Length).Split('x');int w,h;
            if(dims.Length==2&&Int32.TryParse(dims[0],out w)&&Int32.TryParse(dims[1],out h)){
                Width=Math.Max(840,Math.Min(1920,w));Height=Math.Max(540,Math.Min(1440,h));
            }
        }
    }
    readonly List<WebView2CompositionControl> overlayFixtureReaders=new List<WebView2CompositionControl>();
    bool overlayFixtureBaseline;
    int overlayFixtureMode,overlayFixtureBlocked;
    readonly System.Diagnostics.Stopwatch overlayFixtureClock=new System.Diagnostics.Stopwatch();
    string OverlayFixtureLog {get{return Path.Combine(folder,"overlay-fixture.jsonl");}}
    const string foregroundFixture=@"<!doctype html><html><head><meta charset='UTF-8'><style>body{margin:0;background:#13141a;color:#dce0ed;font:18px sans-serif}header{background:#292c38;padding:20px 28px;border-bottom:1px solid #454858}main{padding:45px}section{background:#20222d;border:1px solid #454858;min-height:340px;display:grid;place-items:center}</style></head><body><header>Foreground synthetic page</header><main><section>Visible test surface</section><p>No real service, account or media.</p></main></body></html>";
    static string BackgroundFixture(int id){
        return @"<!doctype html><html><head><meta charset='UTF-8'><style>html{background:#ffffff;overflow-y:scroll}body{margin:0;color:#17212a;background:#fff;font:16px sans-serif;min-height:2400px}header{height:94px;box-sizing:border-box;position:sticky;top:0;padding:14px 24px;background:#fff;border-bottom:2px solid #cfd6dd;display:flex;align-items:center;gap:28px}input{font:inherit;width:300px;background:#fff;color:#333;border:1px solid #88929e;border-radius:4px;padding:10px}aside{position:fixed;right:0;top:0;height:100vh;width:12px;background:#d2d6dd;border-left:1px solid #c1c7cd}main{padding:40px}</style></head><body><header><b>Synthetic background "+id+@"</b><input value='Fixture search' readonly><span>Fixture notices</span></header><aside></aside><main>Background reader test data only.</main><script>window.fixtureTicks=0;window.fixtureCommands=0;setInterval(()=>window.fixtureTicks++,250)</script></body></html>";
    }
    async Task OpenOverlayFixtureView(WebView2CompositionControl view,CoreWebView2Environment env,string html){
        view.Focusable=false;view.IsHitTestVisible=false;
        await view.EnsureCoreWebView2Async(env);
        var w=view.CoreWebView2;
        w.Settings.IsWebMessageEnabled=false;w.Settings.AreHostObjectsAllowed=false;
        w.Settings.AreDefaultScriptDialogsEnabled=false;
        w.Settings.IsPasswordAutosaveEnabled=false;w.Settings.IsGeneralAutofillEnabled=false;
        w.IsMuted=true;
        w.NewWindowRequested+=(s,e)=>e.Handled=true;
        w.PermissionRequested+=(s,e)=>e.State=CoreWebView2PermissionState.Deny;
        w.DownloadStarting+=(s,e)=>e.Cancel=true;
        w.LaunchingExternalUriScheme+=(s,e)=>e.Cancel=true;
        w.NavigationStarting+=(s,e)=>{if(e.Uri!="about:blank"&&!e.Uri.StartsWith("data:text/html",StringComparison.OrdinalIgnoreCase))e.Cancel=true;};
        w.AddWebResourceRequestedFilter("*",CoreWebView2WebResourceContext.All);
        w.WebResourceRequested+=(s,e)=>{
            if(e.Request.Uri=="about:blank"||e.Request.Uri.StartsWith("data:text/html",StringComparison.OrdinalIgnoreCase))return;
            overlayFixtureBlocked++;
            e.Response=env.CreateWebResourceResponse(new MemoryStream(new byte[0]),403,"Offline fixture","Content-Type: text/plain");
        };
        var loaded=new TaskCompletionSource<bool>();
        w.NavigationCompleted+=(s,e)=>loaded.TrySetResult(e.IsSuccess);
        w.NavigateToString(html);
        if(await Task.WhenAny(loaded.Task,Task.Delay(10000))!=loaded.Task||!loaded.Task.Result)
            throw new InvalidOperationException("Synthetic view did not load");
    }
    void SetOverlayFixtureChrome(){
        ShowPart(tabDeck,true);
        ShowPart(bar,overlayFixtureMode==0);
        ShowPart(tabBar,overlayFixtureMode==1);
        status.Text="Synthetic foreground / offline fixture";
        tabInfo.Text="Synthetic reader / offline fixture";
        actions.IsHitTestVisible=false;tabDeck.IsHitTestVisible=false;tabBar.IsHitTestVisible=false;
        UpdateLayout();
    }
    void AttachOverlayFixtureReader(WebView2CompositionControl view){
        if(overlayFixtureBaseline)rootView.Children.Insert(0,view);
        else AttachBackgroundReader(view);
        overlayFixtureReaders.Add(view);
    }
    void RemoveOverlayFixtureReader(WebView2CompositionControl view){
        if(!overlayFixtureReaders.Remove(view))return;
        if(overlayFixtureBaseline)rootView.Children.Remove(view);
        else DetachBackgroundReader(view);
        view.Dispose();
    }
    double[] FixtureBounds(FrameworkElement element){
        if(element==null||!element.IsVisible)return new double[]{-1,-1,0,0};
        try{var p=element.TranslatePoint(new Point(),rootView);return new[]{p.X,p.Y,element.ActualWidth,element.ActualHeight};}
        catch{return new double[]{-1,-1,0,0};}
    }
    async Task OverlayFixtureRecord(string stage){
        if(closed)return;
        UpdateLayout();
        var readersInfo=new List<object>();
        foreach(var view in overlayFixtureReaders.ToArray()){
            try{
                var w=view.CoreWebView2;
                if(w==null)continue;
                var ticks=await w.ExecuteScriptAsync("window.fixtureTicks||0");
                var commands=await w.ExecuteScriptAsync("++window.fixtureCommands");
                var vis=await w.ExecuteScriptAsync("document.visibilityState");
                if(closed||!overlayFixtureReaders.Contains(view))continue;
                readersInfo.Add(new {bounds=FixtureBounds(view),visible=view.IsVisible,opacity=view.Opacity,
                    visibility=vis,ticks,commands,parent=view.Parent==rootView?"root":"background-host"});
            }catch(Exception){readersInfo.Add(new {error="fixture reader disposed"});}
        }
        if(closed)return;
        File.AppendAllText(OverlayFixtureLog,json.Serialize(new{stage,baseline=overlayFixtureBaseline,language=IlamaLanguage.Current,
            milliseconds=overlayFixtureClock.ElapsedMilliseconds,mode=overlayFixtureMode,width=rootView.ActualWidth,height=rootView.ActualHeight,
            tabDeck=FixtureBounds(tabDeck),playerBar=FixtureBounds(bar),readerBar=FixtureBounds(tabBar),foreground=FixtureBounds(site),
            readers=readersInfo,blockedRequests=overlayFixtureBlocked})+Environment.NewLine);
    }
    async Task RunOverlayFixture(CoreWebView2Environment env){
        if(!OverlayFixtureRequested)return;
        overlayFixtureBaseline=Environment.GetCommandLineArgs().Contains("--overlay-baseline");
        int hold=15000;
        var setting=Environment.GetCommandLineArgs().FirstOrDefault(a=>a.StartsWith("--overlay-hold-ms=",StringComparison.Ordinal));
        int requested;
        if(setting!=null&&Int32.TryParse(setting.Substring("--overlay-hold-ms=".Length),NumberStyles.Integer,CultureInfo.InvariantCulture,out requested))
            hold=Math.Max(6000,Math.Min(30000,requested));
        Title="ILAMA - synthetic overlay fixture";
        overlayFixtureClock.Start();
        try{
            if(overlayFixtureBaseline){
                rootView.Background=null;frame.Background=null;chromeHost.Background=null;
                tabDeck.Background=null;bar.Background=null;tabBar.Background=null;
            }
            var front=site;
            ShowPart(home,false);ShowPart(front,true);ShowPart(splash,false);
            await OpenOverlayFixtureView(front,env,foregroundFixture);
            var a=new PageTab{Title="Fixture page A",Kind=OfficialTab,Sequence=1,Address="about:blank",View=front,Ready=Task.FromResult(true)};
            var b=new PageTab{Title="Fixture page B",Kind=OfficialTab,Sequence=2,Address="about:blank",View=new WebView2CompositionControl()};
            pages.Add(a);pages.Add(b);activePage=a;
            PaintTabs();
            foreach(var item in new[]{preload,toggle,resume,enhance,links,saveVideo})ShowPart(item,true);
            SetOverlayFixtureChrome();
            PreviewKeyDown+=async(s,e)=>{
                if(e.Key!=Key.F8||closed)return;
                e.Handled=true;overlayFixtureMode=(overlayFixtureMode+1)%3;SetOverlayFixtureChrome();
                await OverlayFixtureRecord("chrome-changed");
            };
            for(int i=1;i<=2;i++){
                var bg=new WebView2CompositionControl{Focusable=false,IsHitTestVisible=false,DefaultBackgroundColor=System.Drawing.Color.White};
                AttachOverlayFixtureReader(bg);
                await OpenOverlayFixtureView(bg,env,BackgroundFixture(i));
            }
            await Task.Delay(800);await OverlayFixtureRecord("both-ready");
            if(Environment.GetCommandLineArgs().Contains("--overlay-auto-cycle")){
                await Task.Delay(hold/4);
                if(closed)return;
                overlayFixtureMode=1;SetOverlayFixtureChrome();await OverlayFixtureRecord("auto-reader");
                await Task.Delay(hold/4);
                if(closed)return;
                overlayFixtureMode=2;SetOverlayFixtureChrome();await OverlayFixtureRecord("both-mid");
                await Task.Delay(hold/4);
                if(closed)return;
                overlayFixtureMode=0;SetOverlayFixtureChrome();await OverlayFixtureRecord("auto-player");
                await Task.Delay(hold/4);
            }else{
                await Task.Delay(hold/2);await OverlayFixtureRecord("both-mid");
                await Task.Delay(hold/2);
            }
            if(closed)return;
            RemoveOverlayFixtureReader(overlayFixtureReaders[0]);
            await Task.Delay(800);await OverlayFixtureRecord("first-removed");
            await Task.Delay(hold/2);
            if(closed)return;
            RemoveOverlayFixtureReader(overlayFixtureReaders[0]);
            await Task.Delay(400);await OverlayFixtureRecord("all-removed");
        }catch(Exception ex){
            if(!closed)File.AppendAllText(OverlayFixtureLog,json.Serialize(new{stage="error",message=ex.GetType().Name+": "+ex.Message})+Environment.NewLine);
        }finally{
            foreach(var view in overlayFixtureReaders.ToArray())try{RemoveOverlayFixtureReader(view);}catch{}
        }
        // The automated fixture owns this isolated window and can close it
        // without relying on a taskbar handle or touching an ordinary instance.
        if(!closed&&Environment.GetCommandLineArgs().Contains("--overlay-auto-exit")){
            await Task.Delay(600);
            if(!closed)Close();
        }
    }
}
