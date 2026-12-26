using System.Windows.Controls;
using System;
using System.IO;
using System.Drawing;
using System.Windows;
using System.Web.Script.Serialization;
using Microsoft.Web.WebView2.Core;

using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
using System.Diagnostics;
using System.Linq;
using System.Collections.Generic;

partial class Luma {
    string folder=IlamaLanguage.DataFolder;
    string assets=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"ui");
    string script, last="", lastVideo="", lastProgress="";
    bool busy, running, cancel, closed;
    Stopwatch navigation=new Stopwatch();
    string connection="";
    int connectionKind;
    JavaScriptSerializer json=new JavaScriptSerializer{MaxJsonLength=16000000};
    class Snapshot {public string url{get;set;} public Dictionary<string,object>[] rows{get;set;}}
    const string root="https://www.iwara.tv/";
    const string local="https://luma.invalid/index.html";
    static bool Safe(string url) {
        Uri u;
        return Uri.TryCreate(url,UriKind.Absolute,out u)&&u.Scheme=="https"&&u.IsDefaultPort&&u.UserInfo==""&&(u.Host=="www.iwara.tv"||u.Host=="iwara.tv");
    }
    void Post(object data){if(!closed)home.CoreWebView2.PostWebMessageAsJson(json.Serialize(data));}
    Luma(){
        site=primarySite=idlePlayer;LoadPageTheme();BuildShell();ConfigureOverlayFixtureWindow();ConfigureTabDesignFixtureWindow();ConfigureNewTabFocusFixtureWindow();ConfigureTabStashFixtureWindow();

        playerBack=Btn(IlamaLanguage.T("← 戻る"),()=>GoHistory(false));
        playerForward=Btn(IlamaLanguage.T("進む →"),()=>GoHistory(true));
        StyleHistory(playerBack,playerForward,Btn(IlamaLanguage.T("再読込"),ManualRetry));
        Btn(IlamaLanguage.T("ホーム"),()=>Navigate(root));
        tabReturn=Btn(IlamaLanguage.T("一覧へ戻る"),()=>OpenTab(returnIndex));ShowPart(tabReturn,false);
        playerArticle=Btn(IlamaLanguage.T("掲載記事を表示"),OriginalFromPlayer);ShowPart(playerArticle,false);
        moreIwara=Btn("Iwara  ▾",IwaraMenu);
        moreIwara.ToolTip=IlamaLanguage.T("いいね・候補に追加・外部ブラウザ");
        iwaraDark=Btn(IlamaLanguage.T("ダーク"),()=>TogglePageTheme(true));ShadeLabel(iwaraDark,"iwara.tv");
        prevList=Btn(IlamaLanguage.T("◀ 前の作品"),()=>StepQueue(-1));
        nextList=Btn(IlamaLanguage.T("次の作品 ▶"),()=>StepQueue(1));
        preload=Btn(IlamaLanguage.T("先読み"),()=>VideoControl(false));
        toggle=Btn(IlamaLanguage.T("▶ 再生"),()=>VideoControl(true));
        resume=Btn(IlamaLanguage.T("続きから"),()=>Resume());
        toggle.MinWidth=106;if(IlamaLanguage.Current=="ja")toggle.Width=106;
        enhance=Btn(IlamaLanguage.T("✦ 高画質"),()=>Cinema(false),true);
        enhance.ToolTip=IlamaLanguage.T("画面に合わせてアップスケール  •  標準 / 自然 / くっきり");
        links=Btn(IlamaLanguage.T("作者リンク"),ToggleLinks);
        links.ToolTip=IlamaLanguage.T("概要欄の続き・完全版・支援先・SNS");
        saveVideo=Btn(IlamaLanguage.T("↓ 保存"),()=>ExportMenu(true),true);
        links.MinWidth=112;if(IlamaLanguage.Current=="ja")links.Width=112;
        iwaraDark.MinWidth=99;if(IlamaLanguage.Current=="ja")iwaraDark.Width=99;
        foreach(Button b in actions.Children.OfType<Button>())CompactTool(b);
        // Keep playback commands together when the window gets narrow.
        var playbackTools=new WrapPanel();
        foreach(var command in new[]{prevList,nextList,toggle,resume,enhance,saveVideo,links,preload}){
            actions.Children.Remove(command);playbackTools.Children.Add(command);
        }
        actions.Children.Add(playbackTools);
        ControlsForVideo(false);
        Closing+=(s,e)=>{
            if(saving||pendingSave){MessageBox.Show(this,IlamaLanguage.T("保存処理が進行中です。完了を待つか「動画の保存」で中止してください。"));e.Cancel=true;return;}
            if(!IlamaLanguage.Isolated&&ShouldPark()){e.Cancel=true;return;}
            closed=true;StopCircle();StopCatalog();cancel=true;tick.Stop();updateClock.Stop();};
        Loaded+=async(s,e)=>{
            try{
                Directory.CreateDirectory(folder);
                script=File.ReadAllText(Path.Combine(assets,"scan.js"));
                LoadNewTabFocusPreference();LoadTabStash();
                var settings=Options();
                if(IlamaLanguage.Isolated)settings=new CoreWebView2EnvironmentOptions("--disable-background-networking --proxy-server=http://127.0.0.1:9 --proxy-bypass-list=luma.invalid");
                var env=await CoreWebView2Environment.CreateAsync(null,Path.Combine(folder,"browser"),settings);
                Task loadRules=IlamaLanguage.Isolated?Task.FromResult(0):LoadRules();
                await home.EnsureCoreWebView2Async(env);
                home.CoreWebView2.SetVirtualHostNameToFolderMapping("luma.invalid",assets,CoreWebView2HostResourceAccessKind.Deny);
                home.CoreWebView2.NavigationStarting+=(o,a)=>{a.Cancel=a.Uri!=local;};
                home.CoreWebView2.NewWindowRequested+=(o,a)=>{a.Handled=true;};
                // A document-created script runs before any local UI JavaScript. Values are whitelisted.
                await home.CoreWebView2.AddScriptToExecuteOnDocumentCreatedAsync(
                    "globalThis.ILAMA_BOOT_LOCALE="+json.Serialize(IlamaLanguage.Current)+
                    ";globalThis.ILAMA_BOOT_PREFERENCE="+json.Serialize(IlamaLanguage.Preference)+
                    ";globalThis.ILAMA_OFFLINE_TEST="+(IlamaLanguage.Isolated?"true":"false")+";");
                if(IlamaLanguage.Isolated){
                    home.CoreWebView2.AddWebResourceRequestedFilter("*",CoreWebView2WebResourceContext.All);
                    home.CoreWebView2.WebResourceRequested+=(o,a)=>{
                        Uri u;
                        if(Uri.TryCreate(a.Request.Uri,UriKind.Absolute,out u)&&u.Scheme=="https"&&u.Host=="luma.invalid")return;
                        a.Response=env.CreateWebResourceResponse(new MemoryStream(new byte[0]),403,"Offline test","Content-Type: text/plain");
                    };
                }
                home.CoreWebView2.WebMessageReceived+=(o,a)=>{
                    if(a.Source!=local)return;
                    try{Command(a.TryGetWebMessageAsString());}catch(Exception){Post(new {note=IlamaLanguage.T("操作を完了できませんでした")});}
                };
                if(IlamaLanguage.Isolated){
                    home.CoreWebView2.NavigationCompleted+=(o,a)=>{
                        ShowPart(splash,false);
                        if(a.IsSuccess)Post(new {version=typeof(Luma).Assembly.GetName().Version.ToString(2)});
                    };
                    home.Source=new Uri(local);
                    if(TabStashFixtureRequested)await RunTabStashFixture(env);
                    else if(NewTabFocusFixtureRequested)await RunNewTabFocusFixture(env);
                    else if(TabDesignFixtureRequested)await RunTabDesignFixture(env);
                    else if(OverlayFixtureRequested)await RunOverlayFixture(env);
                    return;
                }
                ShowPart(site,true);
                await site.EnsureCoreWebView2Async(env);
                ShowPart(site,false);
                var w=site.CoreWebView2;
                await loadRules;
                await PreparePlayer(w,env);
                home.CoreWebView2.ContainsFullScreenElementChanged+=(o,a)=>{if(home.IsVisible)FullScreen(home.CoreWebView2.ContainsFullScreenElement);};
                await SetupTransfer(env);
                tick.Tick+=(o,a)=>Scan(false);
                ShowPart(feed,true);
                await feed.EnsureCoreWebView2Async(env);
                ShowPart(feed,false);
                await InstallShield(feed.CoreWebView2,env);
                feed.CoreWebView2.Settings.IsWebMessageEnabled=false;
                feed.CoreWebView2.NavigationStarting+=(o,a)=>{if(!Safe(a.Uri))a.Cancel=true;};
                feed.CoreWebView2.NewWindowRequested+=(o,a)=>a.Handled=true;
                feed.CoreWebView2.IsMuted=true;
                feed.CoreWebView2.WebResourceResponseReceived+=FavoriteResponse;
                feed.CoreWebView2.WebResourceResponseReceived+=OnSocialResponse;
                SetCache(env);
                readyToPark=true;
                home.CoreWebView2.NavigationCompleted+=(o,a)=>{
                    ShowPart(splash,false);
                    if(a.IsSuccess)Post(new {version=typeof(Luma).Assembly.GetName().Version.ToString(2)});
                };
                home.Source=new Uri(local);
                ScheduleRules();
            }catch(Exception ex){
                if(closed)return;
                readyToPark=false;
                MessageBox.Show(IlamaLanguage.T("WebView2 を起動できませんでした。旧版が起動中の場合は終了して再度お試しください。\n")+ex.Message);Close();}
        };
    }
    void ControlsForVideo(bool yes){
        foreach(var b in new[]{preload,toggle,resume,saveVideo,enhance,links})ShowPart(b,yes);
        UpdateQueue(yes?KeyOf(site.CoreWebView2.Source):"");
        metric.Text="";
    }
    void Command(string cmd){
        if(cmd.StartsWith("tabStash:",StringComparison.Ordinal)){
            if(!IlamaLanguage.Isolated||TabStashFixtureRequested)HandleTabStashCommand(cmd);
            return;
        }
        if(NewTabFocusCommand(cmd))return;
        if(cmd.StartsWith("language:",StringComparison.Ordinal)){
            string requested=cmd.Substring(9);
            bool ok=IlamaLanguage.SavePreference(requested);
            Post(new {languageState=true,languagePreference=IlamaLanguage.Preference,languageCurrent=IlamaLanguage.Current,languageSaved=ok});
            return;
        }
        if(IlamaLanguage.Isolated){
            // Local UI verification never initializes remote readers or executes external commands.
            if(cmd=="info")Info();
            else if(cmd.StartsWith("config:",StringComparison.Ordinal))Configure(cmd.Substring(7));
            return;
        }
        if(commitId!=null&&(cmd=="ok:"+commitId||cmd=="fail:"+commitId)){
            committed.TrySetResult(cmd.StartsWith("ok:"));return;
        }
        if(cmd.StartsWith("circle:",StringComparison.Ordinal)){CircleCommand(cmd);return;}
        if(cmd.StartsWith("rules:",StringComparison.Ordinal)){ReceiveRules(cmd.Substring(6));return;}
        if(cmd.StartsWith("newPage:",StringComparison.Ordinal)){
            string u=cmd.Substring(8);
            int kind=LinkKind(u);
            if(kind==OfficialTab||kind==4||kind>=0&&kind<4&&u==TabRoot(kind))NewPage(kind,u,null);
            return;
        }
        if(TabCommand(cmd))return;
        if(cmd.StartsWith("openCatalog:",StringComparison.Ordinal)){OpenCatalogLink(cmd.Substring(12));return;}
        if(cmd.StartsWith("iwaSearch:",StringComparison.Ordinal)){ReadOfficialSearch(cmd.Substring(10));return;}
        if(cmd.StartsWith("catalog:",StringComparison.Ordinal)){ReadCatalog(cmd.Substring(8));return;}
        switch(cmd){
        case "park":Park();break;
        case "catalogStop":StopCatalog();break;
        case "updateRules":CheckRules(true);break;
        case "cinema":Cinema(true);break;
        case "exports":ExportMenu(false);break;
        case "refreshQuality":case "qualities":LoadChoices(cmd=="refreshQuality");break;
        case "pick":PickFile();break;
        case "cancelExport":CancelJob();break;
        case "openFolder":Process.Start(new ProcessStartInfo(Exports()){UseShellExecute=true});break;
        case "refresh":SyncCandidates(1);break;
        case "allLikes":SyncFavorites("both");break;
        case "likes":SyncFavorites("video",true);break;
        case "images":SyncFavorites("image",true);break;
        case "pages":case "deep":SyncFavorites("video");break;
        case "imagePages":SyncFavorites("image");break;
        case "wide":SyncCandidates(3);break;
        case "cancel":cancel=true;feed.Stop();break;
        case "newTab":NewMenu(plusTab,null);break;
        case "site":ShowSite(true);break;
        case "official":Navigate(root+"favorites/videos");break;
        case "discover":Navigate(root+"videos");break;
        case "info":Info();break;
        case "forget":cancel=true;ClearResume();break;
        default:
            if(cmd.StartsWith("range:")){
                var parts=cmd.Split(':');int a,b;
                if(parts.Length==4&&Int32.TryParse(parts[2],out a)&&Int32.TryParse(parts[3],out b)&&a>=0&&a<=1000&&b>=0&&b<=1000){
                    if(parts[1]=="pool"&&a>0)SyncCandidates(a);
                    else if(new[]{"video","image","both"}.Contains(parts[1]))SyncFavorites(parts[1],false,a,b);
                }
            }
            else if(cmd.StartsWith("social:"))SyncSocial(cmd.Substring(7));
            else if(cmd.StartsWith("queue:"))StartQueue(cmd.Substring(6));
            else if(cmd.StartsWith("config:"))Configure(cmd.Substring(7));
            else if(cmd.StartsWith("export:"))StartJob(cmd.Substring(7));
            else if(Safe(cmd))Navigate(cmd);
            break;
        }
    }
    async void Pause(){
        if(site.Source==null||!Safe(site.Source.AbsoluteUri))return;
        try{await site.ExecuteScriptAsync("document.querySelectorAll('video,audio').forEach(v=>v.pause())");}catch{}
    }
    static bool PlaybackResource(Uri u,string key){
        if(u.Scheme!="https"||!u.IsDefaultPort||u.UserInfo!=""||String.IsNullOrEmpty(key))return false;
        return u.Host=="api.iwara.tv"?u.AbsolutePath.TrimEnd('/')=="/"+key:
            Safe(u.AbsoluteUri)&&KeyOf(u.AbsoluteUri)==key;
    }
    async Task PreparePlayer(CoreWebView2 w,CoreWebView2Environment env){
        await SetPageTheme(w,"iwara.tv");
        await InstallShield(w,env);
        await InstallDelivery(w);
        w.Settings.IsWebMessageEnabled=false;
        w.WebResourceResponseReceived+=SeeCatalog;
        w.WebResourceResponseReceived+=ReadPosterIds;
        w.MemoryUsageTargetLevel=CoreWebView2MemoryUsageTargetLevel.Normal;
        w.WebResourceResponseReceived+=(o,a)=>{
            try{
                if(closed||site.CoreWebView2!=w||!Safe(w.Source))return;
                var uri=new Uri(a.Request.Uri);
                var key=KeyOf(w.Source);
                if(key!=""&&!PlaybackResource(uri,key))return;
                int code=a.Response.StatusCode;
                if(key!=""&&uri.Host=="api.iwara.tv"&&a.Request.Method=="GET"&&(code==404||code==410)){
                    connectionKind=0;
                    connection=IlamaLanguage.T("Iwaraで作品を取得できません（{0}）",code)+(playerArticle.IsVisible?IlamaLanguage.T("　掲載記事を確認できます"):"");
                    return;
                }
                if((uri.Host=="api.iwara.tv"||uri.Host=="www.iwara.tv")&&(code==429||code>=500)){
                    if(code==429){connectionKind=429;connection=IlamaLanguage.T("アクセス集中　時間を置いて再試行");}
                    else if(connectionKind!=429){
                        connectionKind=500;
                        serverFailure=DateTime.UtcNow;
                        connection=IlamaLanguage.T("配信元の応答エラー {0}",code)+(serverRetried?IlamaLanguage.T("　時間を置いて再試行"):IlamaLanguage.T("　6秒後に再試行"));
                    }
                }
            }catch{}
        };
        w.NavigationStarting+=(o,a)=>{
            if(a.Uri=="about:blank"&&w==idlePlayer.CoreWebView2&&!pages.Any(t=>t.View==idlePlayer))return;
            if(site.CoreWebView2!=w||!site.IsVisible){a.Cancel=!Safe(a.Uri);return;}
            if(Safe(a.Uri)&&KeyOf(a.Uri)!="")BeginStartup(a.Uri,false);
            if(!Safe(a.Uri)){a.Cancel=true;status.Text=IlamaLanguage.T("Iwara.tv のみ表示できます");}};
        w.NewWindowRequested+=(o,a)=>{a.Handled=true;if(a.IsUserInitiated&&site.IsVisible&&site.CoreWebView2==w&&Safe(a.Uri))
            OpenOfficialPopup(activePage,w,a.Uri,false);
        };
        AttachLinkMenu(w,()=>site.IsVisible&&site.CoreWebView2==w?activePage:null,Safe,
            (source,dest,background)=>OpenOfficialPopup(source,w,dest,background));
        w.HistoryChanged+=(o,a)=>{if(!closed&&site.CoreWebView2==w)HistoryState();};
        w.SourceChanged+=(o,a)=>{
            if(site.CoreWebView2!=w||!site.IsVisible)return;
            if(screen==site)EndCinema();ResetLinks();
            last="";lastProgress="";lastVideo="";resumeAt=0;status.Text=IlamaLanguage.T("読み込み中…");
            playerSecond=playerDuration=0;
            BeginStartup(w.Source,false);
            ShowPart(playerArticle,sourceVideo!=""&&sourceVideo==KeyOf(w.Source)&&ArticleUrl(returnIndex,sourceArticle));
            if(pendingSave&&pendingKey!=SourceKey()){pendingSave=false;Report(IlamaLanguage.T("別のページに移動したため保存待ちを解除しました"),false);}
            ControlsForVideo(Safe(w.Source)&&KeyOf(w.Source)!="");
        };
        w.NavigationCompleted+=(o,a)=>{if(site.CoreWebView2==w&&!a.IsSuccess&&a.WebErrorStatus!=CoreWebView2WebErrorStatus.OperationCanceled){connectionKind=0;connection=status.Text=IlamaLanguage.T("接続失敗 ・ 再読込してください");}};
        w.ContainsFullScreenElementChanged+=(o,a)=>{if(site.CoreWebView2==w&&site.IsVisible)FullScreen(w.ContainsFullScreenElement);};
    }
    // Associate custom posters during ordinary browsing, without another request.
    async void ReadPosterIds(object sender,CoreWebView2WebResourceResponseReceivedEventArgs e){
        try{
            var uri=new Uri(e.Request.Uri);
            if(uri.Host!="api.iwara.tv"||e.Request.Method!="GET"||e.Response.StatusCode!=200)return;
            var path=uri.AbsolutePath.TrimEnd('/');
            if(path!="/videos"&&path!="/favorites/videos"&&!path.StartsWith("/playlist/"))return;
            using(var stream=await e.Response.GetContentAsync())
            using(var reader=new StreamReader(stream)){
                var page=json.Deserialize<SocialPage>(await reader.ReadToEndAsync());
                if(page==null||page.results==null)return;
                var map=new Dictionary<string,string>();
                foreach(var item in page.results){
                    var row=ObjectField(item,"video")??item;
                    string id=Field(row,"id"),file=Field(ObjectField(row,"file"),"id");
                    if(GoodId(id)&&GoodId(file))map["video/"+id]=file;
                }
                if(map.Count>0)Post(new {previewIds=map});
            }
        }catch{ /* Optional metadata. Keep the original cover on failure. */ }
    }
    async void Scan(bool manual){
        if(busy||site.Source==null||!Safe(site.Source.AbsoluteUri)||!site.IsVisible)return;
        busy=true;
        try{
            string url=site.Source.AbsoluteUri,path=site.Source.AbsolutePath;
            bool player=path.StartsWith("/video/");
            if(player){
                if(await CheckPrompt()){EndCinema();CloseLinks();return;}
                await ObserveVideo(url);
                if(playerDuration>0||navigation.Elapsed.TotalSeconds>8)FindCredits(false);
                if(!site.IsVisible||site.Source.AbsoluteUri!=url)return;
            }
            if(!manual&&player&&(last!=""||playerDuration==0))return;
            string raw=await site.ExecuteScriptAsync(script);
            Snapshot snap=json.Deserialize<Snapshot>(raw);
            if(snap==null||!Safe(snap.url)||new Uri(snap.url)!=site.Source||!site.IsVisible)return;
            int n=snap.rows.Length;
            if(n==0){if(!player)status.Text=connection!=""?connection:IlamaLanguage.T("作品の読み込み待ち");return;}
            bool liked=Regex.IsMatch(path,@"^/favorites/(videos|images)/?$");
            if(!manual&&!liked&&!Regex.IsMatch(path,@"^/(video|image)/|^/videos/?$")){status.Text=IlamaLanguage.T("{0} 件を検出",n);return;}
            if(raw!=last||manual){
                Post(new {kind=liked?"like":"pool",rows=snap.rows,current=path,manual=manual});
                last=raw;
            }
            if(!player||manual)status.Text=liked?IlamaLanguage.T("{0} 件 • いいねを取り込みました",n):IlamaLanguage.T("{0} 件 • 候補を取り込みました",n);
        }catch(Exception){if(!closed)status.Text=IlamaLanguage.T("ページを確認中…");}finally{busy=false;}
    }
    async void SyncCandidates(int max){
        if(running){Post(new {note=IlamaLanguage.T("現在の更新が終わるまでお待ちください")});return;}
        running=true;cancel=false;
        int pages=0,count=0;
        string reason="";
        try{
            var q=new SocialQuery{kind="chart",sort="date"};
            var seen=new HashSet<string>();
            long start=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            for(int n=0;n<max;n++){
                Post(new {sync=true,progress=IlamaLanguage.T("{0} / {1} ページ目　{2} 件取得済み",n+1,max,count)});
                var data=await SocialFetch(q,ChartRoute(q),n,false);
                var items=data.results.Select(r=>Describe(r,"videos")).Where(x=>x!=null&&seen.Add(x.key)).ToList();
                if(items.Count==0&&data.results.Length>0)throw new InvalidDataException(IlamaLanguage.T("重複ページのため停止"));
                await AddPictures(items,"videos");
                if(cancel||closed)break;
                var fresh=items.Where(x=>!x.liked).ToArray();
                Post(new {kind="pool",rows=fresh,current="/videos",bulk=true,baseTime=start-count});
                count+=fresh.Length;pages++;
                if((long)(n+1)*data.limit.Value>=data.count.Value||n+1==max)break;
                await Task.Delay(600);
            }
        }catch(OperationCanceledException){}
        catch(Exception ex){reason=ex is InvalidDataException?ex.Message:IlamaLanguage.T("通信が中断されました");}
        finally{
            running=false;
            if(!closed)Post(new {sync=false,progress=IlamaLanguage.T("{0}{1} ページ・候補 {2} 件　{3}",cancel?IlamaLanguage.T("停止　"):"",pages,count,reason)});
        }
    }
}
