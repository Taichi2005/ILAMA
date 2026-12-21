using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

partial class Luma {
    const string FantiaStart="https://fantia.jp/";
    const string BoxStart="https://www.fanbox.cc/";
    readonly Dictionary<string,CancellationTokenSource> circleRuns=new Dictionary<string,CancellationTokenSource>();
    readonly Dictionary<string,TaskCompletionSource<string>> circleReplies=new Dictionary<string,TaskCompletionSource<string>>();
    // Share rate-limit feedback from normal browsing with the background reader.
    // Only response status, Retry-After and request category cross into the home UI.
    void ObserveFanbox(CoreWebView2 w,bool visible){
        w.WebResourceResponseReceived+=(sender,e)=>{
            Uri u;
            if(closed||!Uri.TryCreate(e.Request.Uri,UriKind.Absolute,out u)||u.Scheme!="https"||
               (u.Host!="api.fanbox.cc"&&u.Host!="www.fanbox.cc"))return;
            bool detail=u.Host=="api.fanbox.cc"&&u.AbsolutePath=="/post.info";
            int status=e.Response.StatusCode;
            var headers=e.Response.Headers;
            bool limited=status==429||status==503&&headers.Contains("Retry-After");
            if(!limited&&!(detail&&visible))return;
            string retry=limited&&headers.Contains("Retry-After")?headers.GetHeader("Retry-After"):"";
            Post(new {circleTraffic=true,limited,detail,visible,retry});
        };
    }
    void StopCircle(){foreach(var source in circleRuns.Values.ToArray())source.Cancel();}
    async void CircleCommand(string cmd){
        if(cmd=="circle:stop"){StopCircle();return;}
        if(cmd=="circle:pause:fanbox"){
            CancellationTokenSource run;
            if(circleRuns.TryGetValue("fanbox",out run))run.Cancel();
            return;
        }
        var answer=Regex.Match(cmd,@"^circle:reply:(\d{1,10}:(?:fantia|fanbox)):(.{1,4096})$");
        if(answer.Success){
            TaskCompletionSource<string> sender;
            if(circleReplies.TryGetValue(answer.Groups[1].Value,out sender)){
                var data=json.Deserialize<Dictionary<string,object>>(answer.Groups[2].Value);
                sender.TrySetResult(json.Serialize(data));
            }
            return;
        }
        var m=Regex.Match(cmd,@"^circle:(\d{1,10}):(0|1|2|3|5|10):(all|fantia|fanbox)$");
        if(!m.Success)return;
        var tasks=new[]{"fantia","fanbox"}.Where(k=>m.Groups[3].Value=="all"||m.Groups[3].Value==k)
            .Select(k=>RunCircle(k,m.Groups[1].Value,int.Parse(m.Groups[2].Value)));
        await Task.WhenAll(tasks);
    }
    async Task RunCircle(string k,string ticket,int pages){
        CancellationTokenSource prev;
        if(circleRuns.TryGetValue(k,out prev))prev.Cancel();
        using(var run=new CancellationTokenSource()){
            circleRuns[k]=run;
            try{await ReadCircle(k,ticket,pages,run.Token);}
            finally{CancellationTokenSource current;if(circleRuns.TryGetValue(k,out current)&&current==run)circleRuns.Remove(k);}
        }
    }
    async Task<int> CircleNavigate(CoreWebView2 w,string url,CancellationToken ct){
        var ready=new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        EventHandler<CoreWebView2NavigationCompletedEventArgs> handler=(s,e)=>{
            ready.TrySetResult(e.WebErrorStatus==CoreWebView2WebErrorStatus.OperationCanceled?401:e.HttpStatusCode);
        };
        w.NavigationCompleted+=handler;
        try{
            w.Navigate(url);
            if(await Task.WhenAny(ready.Task,Task.Delay(20000,ct))!=ready.Task){ct.ThrowIfCancellationRequested();return 0;}
            return await ready.Task;
        }finally{w.NavigationCompleted-=handler;}
    }
    bool ViewingCircleSite(bool club){
        Uri address;
        if(activePage==null||activePage.Kind!=4||!tabSurface.IsVisible||!Uri.TryCreate(activePage.Address,UriKind.Absolute,out address))return false;
        return club?address.Host=="fantia.jp":address.Host=="fanbox.cc"||address.Host.EndsWith(".fanbox.cc",StringComparison.OrdinalIgnoreCase);
    }
    async Task YieldToViewer(bool club,Action<object> emit,CancellationToken ct){
        if(!ViewingCircleSite(club))return;
        emit(new {viewing=true});
        while(ViewingCircleSite(club))await Task.Delay(1600,ct);
        emit(new {viewing=false});
    }
    async Task ReadCircle(string service,string ticket,int pages,CancellationToken ct){
        int idle=0;
        bool club=service=="fantia";
        var view=new WebView2CompositionControl{Focusable=false,IsHitTestVisible=false};
        Action<object> emit=data=>{if(!closed&&!ct.IsCancellationRequested)Post(new {circle=service,ticket=ticket,data=data});};
        try{
            rootView.Children.Insert(0,view);
            var env=home.CoreWebView2.Environment;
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
            w.NavigationStarting+=(s,e)=>{
                Uri u;
                if(!Uri.TryCreate(e.Uri,UriKind.Absolute,out u)||!SecureOrigin(u)||
                    !(club?u.Host=="fantia.jp"&&Regex.IsMatch(u.AbsolutePath,@"^/mypage/posts$"):e.Uri==BoxStart))
                    e.Cancel=true;
            };
            // Metadata view only. Visible player tabs use their normal media policy.
            foreach(var type in new[]{CoreWebView2WebResourceContext.Media,CoreWebView2WebResourceContext.Image,CoreWebView2WebResourceContext.Font})
                w.AddWebResourceRequestedFilter("*",type);
            w.WebResourceRequested+=(s,e)=>{
                if(e.ResourceContext==CoreWebView2WebResourceContext.Media||e.ResourceContext==CoreWebView2WebResourceContext.Image||e.ResourceContext==CoreWebView2WebResourceContext.Font)
                    e.Response=env.CreateWebResourceResponse(null,204,"No Content","Cache-Control: no-store");
            };
            if(!club)ObserveFanbox(w,false);
            await InstallShield(w,env);
            ct.ThrowIfCancellationRequested();
            string source=File.ReadAllText(Path.Combine(assets,"circle-source.js")).Replace("__PAGES__",pages.ToString())
                .Replace("__CIRCLE_MEDIA__",File.ReadAllText(Path.Combine(assets,"circle-media.js")));
            if(!club)await YieldToViewer(false,emit,ct);
            int code=await CircleNavigate(w,club?FantiaStart+"mypage/posts":BoxStart,ct);
            ct.ThrowIfCancellationRequested();
            if(code!=200)throw new InvalidDataException(code==401?"login":code==403?"denied":code==429?"limit":"network");
            if(!(await w.ExecuteScriptAsync(source)).Contains("\"started\":true"))throw new InvalidDataException("structure");
            var key=ticket+":"+service;
            while(true){
                await Task.Delay(idle>6?1000:160,ct);
                string snapshot=await w.ExecuteScriptAsync("globalThis.__ilamaCircle?.shift()||null");
                if(snapshot=="null"){
                    if(!String.Equals(w.Source,club?FantiaStart+"mypage/posts":BoxStart,StringComparison.Ordinal))throw new InvalidDataException("login");
                    if(++idle>115)throw new InvalidDataException("network");
                    continue;
                }
                idle=0;
                var item=json.Deserialize<Dictionary<string,object>>(snapshot);
                if(item.ContainsKey("done")||item.ContainsKey("error")){emit(item);return;}
                if(!item.ContainsKey("ask")){emit(item);continue;}
                // Wait before reserving the next request, including after a long viewing session.
                if(item.ContainsKey("permit"))
                    await YieldToViewer(club,emit,ct);
                var reply=new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
                circleReplies[key]=reply;
                try{
                    emit(item);
                    if(await Task.WhenAny(reply.Task,Task.Delay(60000,ct))!=reply.Task){ct.ThrowIfCancellationRequested();throw new InvalidDataException("storage");}
                    ct.ThrowIfCancellationRequested();
                    await w.ExecuteScriptAsync("globalThis.__ilamaReply("+await reply.Task+")");
                }finally{circleReplies.Remove(key);}
            }
        }catch(OperationCanceledException){}
        catch(InvalidDataException ex){emit(new {error=ex.Message});}
        catch(Exception){emit(new {error="network"});}
        finally{
            rootView.Children.Remove(view);view.Dispose();
        }
    }
}
