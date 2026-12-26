using System.Linq;
using System;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

partial class Luma {
    static readonly string[] tabHosts={"sinsimmd.com","erommdtube.com","oreno3d.com","ero-mmd.com"};
    static readonly string[] tabNames={"MMD紳士保管庫","エロMMDTube","俺の3D","エロMMD動画館"};
    static string TabRoot(int i){return "https://"+tabHosts[i]+"/";}
    readonly StackPanel tabBar=new StackPanel{Margin=new Thickness(12,8,12,6)};
    readonly WrapPanel tabActions=new WrapPanel();
    readonly Grid tabSurface=new Grid();
    readonly WebView2CompositionControl[] readers=new WebView2CompositionControl[5];
    readonly Task[] creating=new Task[5];

    readonly TextBlock tabInfo=new TextBlock{Foreground=Ink("#B9BDCF"),VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(9,0,4,0),TextTrimming=TextTrimming.CharacterEllipsis};
    Button playerArticle,workButton,rankButton;
    Button tabReturn,tabShortcut,tabBack,tabForward,tabHome,tabRetry,tabOriginal,tabCancel,tabOutside;
    int tabIndex=-1,returnIndex=-1,jumpId,tabTicket;
    const string confirmFantia=@"(()=>{
        if(window!==top||location.origin!=='https://fantia.jp'||!/^\/posts\/\d+\/?$/.test(location.pathname))return 'skip';
        const buttons=[...document.querySelectorAll('form input[type=submit],form button[type=submit]')].filter(b=>{
            const f=b.form;
            if(!f||f.method.toLowerCase()!=='post'||f.action!=='https://fantia.jp/age_confirmation/confirm'||
                (f.target&&f.target!=='_self')||b.hasAttribute('formaction')||b.hasAttribute('formtarget')||b.hasAttribute('formmethod')||b.disabled)return false;
            const label=(b.tagName==='INPUT'?b.value:b.innerText).normalize('NFKC').replace(/\s+/g,'');
            if(label!=='はい、18歳以上です(続行)'||!b.getClientRects().length||getComputedStyle(b).visibility==='hidden')return false;
            return !b.matches(':disabled')&&getComputedStyle(b).pointerEvents!=='none';

        });
        if(buttons.length!==1)return 'wait';
        const b=buttons[0];
        let r=b.getBoundingClientRect();
        if(r.top<0||r.bottom>innerHeight){b.scrollIntoView({block:'center'});r=b.getBoundingClientRect();}
        const hit=document.elementFromPoint(r.x+r.width/2,r.y+r.height/2);
        if(hit!==b&&!b.contains(hit))return 'wait';
        b.click();return 'clicked';
    })()";
    async void FantiaPrompt(CoreWebView2 w){
        int ticket=tabTicket,visit=postVisit;
        for(int n=0;n<32;n++){
            if(closed||tabIndex!=4||ticket!=tabTicket||visit!=postVisit||ageAttempted||!tabSurface.IsVisible)return;
            Uri here;if(!WebPage(w.Source,out here)||here.Host!="fantia.jp"||here.AbsolutePath.TrimEnd('/')!=new Uri(watchUrl).AbsolutePath.TrimEnd('/'))return;
            try{
                ageClickPending=true;
                string result=await w.ExecuteScriptAsync(confirmFantia);
                if(closed||ticket!=tabTicket||visit!=postVisit)return;
                if(result=="\"clicked\""){
                    ageAttempted=true;
                    await Task.Delay(1800);
                    if(!closed&&visit==postVisit&&ticket==tabTicket)ageClickPending=false;
                    return;
                }
                ageClickPending=false;
                if(result=="\"skip\"")return;
            }catch(Exception){if(ticket==tabTicket&&visit==postVisit)ageClickPending=false;return;}
            await Task.Delay(n<8?180:500);
        }
    }
    Button TabButton(string text,Action run,bool accent=false){
        var button=Btn(text,run,accent);
        actions.Children.Remove(button);
        tabActions.Children.Add(button);
        return button;
    }
    Button frameToggle;
    bool HostedPage(){
        return !closed&&tabIndex==4&&OutsideVideo(watchUrl)&&
            Regex.IsMatch(new Uri(watchUrl).Host,@"^(www\.)?hentaianimezone\.com$");
    }
    const string hostedOrigin="location.origin==='https://pantieshub.net'&&location.pathname==='/player.php'";
    void ClearHosted(){
        hostedPlayer=null;
        ShowPart(frameToggle,false);
    }
    void WatchFrame(CoreWebView2Frame f,WebView2CompositionControl owner){
        Action detach=()=>{
            if(hostedPlayer==f)ClearHosted();
            var old=pages.FirstOrDefault(t=>t.View==owner);
            if(old!=null&&old.Embed==f)old.Embed=null;
        };
        f.NavigationStarting+=(s,e)=>detach();
        f.Destroyed+=(s,e)=>detach();
        f.NavigationCompleted+=async(s,e)=>{
            if(!e.IsSuccess||closed)return;
            try{
                // The frame often finishes loading before its video is inserted.
                // Remember the verified frame immediately, including in a background tab.
                if(await f.ExecuteScriptAsync(hostedOrigin)!="true"||closed||f.IsDestroyed()!=0)return;
                var page=pages.FirstOrDefault(t=>t.View==owner);
                if(page==null||page.Kind!=4)return;
                page.Embed=f;
                if(page!=activePage){
                    await f.ExecuteScriptAsync("document.querySelectorAll('video,audio').forEach(v=>v.pause())");
                    return;
                }
                if(!HostedPage())return;
                hostedPlayer=f;
                ShowPart(frameToggle,true);
            }catch{}
        };
    }
    async void ControlHosted(){
        var f=hostedPlayer;
        if(!HostedPage()||f==null)return;
        int ticket=tabTicket;
        try{
            await readers[4].ExecuteScriptAsync("document.querySelector('iframe[src*=\"pantieshub.net/player.php\"]')?.scrollIntoView({block:'center'})");
            if(!HostedPage()||ticket!=tabTicket||hostedPlayer!=f)return;
            var action=await f.ExecuteScriptAsync(@"(()=>{if(!("+hostedOrigin+@"))return '';
                const v=document.querySelector('video');if(!v||!v.getClientRects().length)return '';
                if(!v.paused){v.pause();return 'pause'}
                v.play().catch(e=>{
                    if(e.name==='NotAllowedError'&&v.isConnected&&!document.hidden&&v.paused&&!v.muted){
                        v.muted=true;v.play().catch(()=>{v.muted=false});
                    }
                });return 'play';
            })()");
            if(action=="\"play\"")await Task.Delay(700);
            if(!HostedPage()||ticket!=tabTicket||hostedPlayer!=f)return;
            var state=await f.ExecuteScriptAsync("(()=>{if(!("+hostedOrigin+"))return 0;const v=document.querySelector('video');return !v||v.paused?0:v.readyState<2?1:v.muted?2:3})()");
            if(ticket==tabTicket&&hostedPlayer==f)
                TabHint(action=="\"pause\""?IlamaLanguage.T("一時停止"):state=="3"?IlamaLanguage.T("動画を再生中"):state=="2"?IlamaLanguage.T("消音で再生中　動画内の音量ボタンで音を出せます"):state=="1"?IlamaLanguage.T("動画を読み込み中"):IlamaLanguage.T("動画内の ▶ を押して再生してください"));
        }catch{if(ticket==tabTicket&&hostedPlayer==f)TabHint(IlamaLanguage.T("動画内の ▶ を押して再生してください"));}
    }
    void BuildDirectoryBar(){
        chromeHost.Children.Add(tabBar);ShowPart(tabBar,false);
        tabBar.Children.Add(tabActions);
        readerDark=TabButton(IlamaLanguage.T("ダーク"),()=>TogglePageTheme(false));
        frameToggle=TabButton(IlamaLanguage.T("▶ / Ⅱ 動画"),ControlHosted,true);frameToggle.ToolTip=IlamaLanguage.T("埋め込み動画を再生・一時停止");ShowPart(frameToggle,false);
        tabOutside=TabButton(IlamaLanguage.T("既定ブラウザ ↗"),()=>OpenCatalogLink(inClub&&PlansUrl!=""?PlansUrl:watchUrl));ShowPart(tabOutside,false);
        tabBar.Children.Add(tabInfo);
        tabInfo.Margin=new Thickness(5,4,5,1);
        tabBack=TabButton(IlamaLanguage.T("← 戻る"),()=>GoHistory(false));
        tabForward=TabButton(IlamaLanguage.T("進む →"),()=>GoHistory(true));
        tabHome=TabButton(IlamaLanguage.T("ホーム"),()=>{if(tabIndex>=0&&tabIndex<4)OpenTab(tabIndex,TabRoot(tabIndex));});
        tabShortcut=TabButton(IlamaLanguage.T("タグ"),()=>{
            if(tabIndex==2||tabIndex==1)OpenTab(tabIndex,TabRoot(tabIndex)+"tags");
            else if(tabIndex==3)OpenTab(3,TabRoot(3)+"detailed-search/");
        });
        var reload=TabButton(IlamaLanguage.T("再読込"),()=>{
            if(tabIndex==4&&(InSubpage||servicePage)){readers[4].CoreWebView2.Reload();return;}
            if(tabIndex>=0)OpenTab(tabIndex,null,true);
        });
        tabCancel=TabButton(IlamaLanguage.T("中止"),()=>{AbortJump();TabHint(IlamaLanguage.T("移動を中止しました"));});
        tabRetry=TabButton(IlamaLanguage.T("再試行"),()=>{
            if(jumpUrl!="")ResolveTile(jumpUrl);
            else if(tabIndex==3&&CurrentArticle()!="")ResolveTile(CurrentArticle());
        });
        plansButton=TabButton(IlamaLanguage.T("プラン一覧"),OpenPlans);ShowPart(plansButton,false);
        workButton=TabButton(IlamaLanguage.T("作品に戻る"),ReturnToWork);ShowPart(workButton,false);
        rankButton=TabButton(IlamaLanguage.T("ランキング"),()=>OpenTab(3,TabRoot(3)+"ranking/"));ShowPart(rankButton,false);
        tabOriginal=TabButton(IlamaLanguage.T("掲載記事を表示"),OpenArticle);
        StyleHistory(tabBack,tabForward,reload);
        tabActions.Children.Clear();
        foreach(var b in new[]{tabBack,tabForward,reload,tabHome,tabShortcut,rankButton,tabCancel,tabRetry,workButton,plansButton,tabOriginal,frameToggle,readerDark,tabOutside}){
            CompactTool(b);tabActions.Children.Add(b);
        }
    }
    readonly System.Collections.Generic.HashSet<string> openedSlugs=new System.Collections.Generic.HashSet<string>();
    void OriginalFromPlayer(){
        if(!ArticleUrl(returnIndex,sourceArticle))return;
        var reader=readers[returnIndex];
        if(reader==null||reader.CoreWebView2==null)return;
        if(reader.CoreWebView2.Source==sourceArticle)OpenTab(returnIndex);
        else OpenTab(returnIndex,sourceArticle,false,true);
    }
    static string MarkedArticle(int i,string url){
        Uri u;
        if(i!=3||!WebPage(url,out u)||u.Fragment!="#ilama-card"||!DetailPath(i,u))return "";
        string article=u.GetLeftPart(UriPartial.Path);
        return ArticleUrl(i,article)&&KnownPage(article)?article:"";
    }
    string CurrentArticle(){
        if(tabIndex!=3||readers[3]==null||readers[3].CoreWebView2==null)return "";
        var url=readers[3].CoreWebView2.Source;
        return ArticleUrl(3,url)&&(DetailPath(3,new Uri(url))||openedSlugs.Contains(url))?url:"";
    }
    void OpenArticle(){LoadArticle(false);}
    void LoadArticle(bool recover){
        if(tabIndex==4){OriginalFromPlayer();return;}
        if(closed||tabIndex<0||tabIndex>=4||jumpUrl==""||!KnownPage(jumpUrl))return;
        var url=jumpUrl;
        if(!ArticleUrl(tabIndex,url))return;
        AbortJump();
        if(tabIndex==3&&!DetailPath(3,new Uri(url))){
            if(openedSlugs.Count>=256)openedSlugs.Clear();
            openedSlugs.Add(url);
        }
        if(url==CurrentArticle()){
            TabHint(ReadyHint(tabIndex,url));return;
        }
        articlePass=url;
        activePage.Nav.RecoverArticle=recover&&tabIndex==3?url:"";
        try{
            TabHint(IlamaLanguage.T("掲載記事を開いています…"));
            readers[tabIndex].CoreWebView2.Navigate(url);
        }catch{
            articlePass="";activePage.Nav.RecoverArticle="";jumpUrl=url;
            TabHint(IlamaLanguage.T("記事を開けませんでした。再試行できます"));
        }
    }
    string ReadyHint(int i,string address){
        return ArticleUrl(i,address)&&(i!=3||DetailPath(i,new Uri(address))||openedSlugs.Contains(address))?IlamaLanguage.T("掲載記事を表示中　・　記事内で作品を選べます"):
            IlamaLanguage.T("{0}　・　作品をクリックすると再生先へ移動します",tabHosts[i]);
    }

    bool TabCommand(string cmd){
        if(cmd.StartsWith("reader:",StringComparison.Ordinal)){
            int i;if(int.TryParse(cmd.Substring(7),out i)&&i>=0&&i<4)OpenTab(i);
        }else if(cmd.StartsWith("resolved:",StringComparison.Ordinal)){
            var r=json.Deserialize<DirectResult>(cmd.Substring(9));
            if(r!=null&&r.id==jumpId&&resolving)FollowTile(r);
        }else if(cmd.StartsWith("watch:",StringComparison.Ordinal)){
            string url=cmd.Substring(6);
            if(OutsideVideo(url)){returnIndex=-1;OpenTab(4,url);}
        }else return false;
        return true;
    }
    static bool OutsideVideo(string url){
        if(url==FantiaStart||url==BoxStart)return true;
        if(!KnownPage(url))return false;
        return Array.IndexOf(tabHosts,new Uri(url).Host)<0;
    }
    void TabHint(string text){
        tabInfo.Text=text;tabInfo.ToolTip=text;
        bool external=tabIndex==4;
        ShowPart(workButton,external&&servicePage);
        ShowPart(rankButton,tabIndex==3);
        ShowPart(plansButton,OnFantiaPost()||external&&clubId!=""&&signingIn);
        tabBack.Content=external&&InSubpage?IlamaLanguage.T("← 作品に戻る"):IlamaLanguage.T("← 戻る");
        ShowPart(tabOutside,external);ShowPart(tabHome,!external);ShowPart(tabForward,true);
        ShowPart(tabShortcut,tabIndex>0&&tabIndex<4);
        tabShortcut.Content=tabIndex==3?IlamaLanguage.T("詳細検索"):IlamaLanguage.T("タグ一覧");
        ShowPart(tabCancel,resolving);
        bool onArticle=jumpUrl==""&&CurrentArticle()!="";
        tabRetry.Content=onArticle?IlamaLanguage.T("配信元を開く"):IlamaLanguage.T("再試行");
        ShowPart(tabRetry,!resolving&&(jumpUrl!=""||onArticle));
        ShowPart(tabOriginal,jumpUrl!=""||external&&ArticleUrl(returnIndex,sourceArticle));
        var v=tabIndex<0?null:readers[tabIndex];
        bool live=v!=null&&v.CoreWebView2!=null;
        tabBack.IsEnabled=external||live&&v.CanGoBack;tabForward.IsEnabled=live&&v.CanGoForward&&!InSubpage;
    }
    void AbortJump(){
        CancellationTokenSource t;
        if(catalogRequests.TryGetValue(-jumpId,out t))t.Cancel();
        jumpId++;resolving=false;jumpUrl="";articlePass="";
    }
    void LeaveTabs(){
        if(activePage!=null)activePage.Nav.RecoverArticle="";
        ShowPart(frameToggle,false);tabTicket++;
        if(resolving)AbortJump();
        else jumpId++;
        tabIndex=-1;
        ShowPart(tabSurface,false);ShowPart(tabBar,false);
        if(tabReturn!=null)ShowPart(tabReturn,false);
        if(playerArticle!=null)ShowPart(playerArticle,false);
    }
    static bool DetailPath(int i,Uri u){
        if(i==0)return Regex.IsMatch(u.AbsolutePath,@"^/blog-entry-\d+\.html$");
        if(i==3)return Regex.IsMatch(u.AbsolutePath,@"^/\d+(?:-\d+)?/?$")||
            (u.Fragment=="#ilama-card"&&Regex.IsMatch(u.AbsolutePath,@"^/[\w.%-]+/?$"));
        return Regex.IsMatch(u.AbsolutePath,@"^/movies/\d{1,10}/?$");
    }
    static bool WebPage(string url,out Uri u){
        return Uri.TryCreate(url,UriKind.Absolute,out u)&&u.Scheme=="https"&&u.IsDefaultPort&&u.UserInfo=="";
    }
    static bool SameWatch(Uri expected,Uri next){
        var path=expected.AbsolutePath.TrimEnd('/');
        if(expected.Host=="www.youtube.com")
            return next.Host==expected.Host&&next.AbsolutePath==path&&next.Query==expected.Query;
        if(expected.Host=="iwara.ai"&&(next.Host=="www.iwara.ai"||next.Host==expected.Host))
            return next.AbsolutePath.TrimEnd('/')==path||next.AbsolutePath.StartsWith(path+"/",StringComparison.Ordinal);
        return (next.Host==expected.Host&&next.AbsolutePath.TrimEnd('/')==path)||FanboxPostAlias(expected,next);
    }
    bool Intercept(int i,string url,bool user){
        Uri u;
        if(!WebPage(url,out u))return true;
        if(i==4)return Decide(activePage,WebAddress(readers[4].CoreWebView2.Source),u,user?Intent.User:Intent.None)==Place.Denied;
        if(u.Host!=tabHosts[i]){
            // Manual fallback inside a user-opened article. Only known watch pages.
            Uri from;
            if(user&&tabIndex==i&&WebPage(readers[i].CoreWebView2.Source,out from)&&ArticleUrl(i,from.GetLeftPart(UriPartial.Path))){
                var match=Regex.Match(u.AbsolutePath,@"^/video/([A-Za-z0-9_-]{3,100})(?:/.*)?$");
                string watch=Safe(url)&&match.Success?root+"video/"+match.Groups[1].Value:u.GetLeftPart(UriPartial.Path);
                var youtube=Regex.Match(url,@"\Ahttps://(?:youtu\.be/|(?:www\.)?youtube\.com/(?:watch\?v=|shorts/|embed/))([A-Za-z0-9_-]{11})(?:[?&#].*)?\z");
                if(youtube.Success)watch="https://www.youtube.com/watch?v="+youtube.Groups[1].Value;
                var old=Regex.Match(url,@"\Ahttps://(?:(?:www|ecchi)\.)?iwara\.tv/videos/([A-Za-z0-9_-]{14,17})/?(?:[?#].*)?\z");
                if(old.Success){match=old;watch=root+"video/"+old.Groups[1].Value;}
                var fanbox=Regex.Match(url,@"\Ahttps://(?:www\.)?fanbox\.cc/@([a-zA-Z0-9-]+)/posts/([0-9]+)/?(?:[?#].*)?\z");
                if(fanbox.Success)watch="https://"+fanbox.Groups[1].Value.ToLowerInvariant()+".fanbox.cc/posts/"+fanbox.Groups[2].Value;
                if(OutsideVideo(watch)||Safe(watch)&&match.Success){
                    int before=tabTicket,selection=jumpId;
                    string origin=from.GetLeftPart(UriPartial.Path);
                    Dispatcher.BeginInvoke(new Action(()=>{
                        if(closed||tabTicket!=before||selection!=jumpId||tabIndex!=i)return;
                        AbortJump();jumpUrl=origin;
                        FollowTile(new DirectResult{count=1,url=watch});
                    }));
                }
            }
            return true;
        }
        if(!DetailPath(i,u))return false;
        string article=u.GetLeftPart(UriPartial.Path);
        if(i==1||i==2)article=article.TrimEnd('/');
        if(articlePass==article){articlePass="";return false;}
        if(tabIndex==i&&user&&ArticleUrl(i,article)&&KnownPage(article)){
            int ticket=tabTicket;
            Dispatcher.BeginInvoke(new Action(()=>{if(!closed&&tabTicket==ticket)ResolveTile(article);}));
        }
        return true;
    }
    async void RetryList(int i,CoreWebView2 w,string target,int visit,int ticket,int code){
        TabHint(IlamaLanguage.T("{0}　・　サーバー応答エラー {1}　6秒後に一度だけ再試行します",tabNames[i],code));
        await Task.Delay(6000);
        if(closed||tabIndex!=i||ticket!=tabTicket||activePage==null||visit!=activePage.Nav.Visit||resolving||jumpUrl!="")return;
        try{
            if(w.Source!=target)return;
            activePage.Nav.Retry=target;
            w.Navigate(target);
        }catch{activePage.Nav.Retry="";TabHint(IlamaLanguage.T("再読込してください"));}
    }
    async Task CreateReader(PageTab page){
        int i=page.Kind;var v=page.View;var nav=page.Nav;
        var env=home.CoreWebView2.Environment;
        await v.EnsureCoreWebView2Async(env);
        if(closed||!pages.Contains(page))return;
        var w=v.CoreWebView2;
        w.Settings.IsWebMessageEnabled=false;w.Settings.AreHostObjectsAllowed=false;
        w.Settings.AreDefaultScriptDialogsEnabled=false;
        w.Settings.IsPasswordAutosaveEnabled=false;w.Settings.IsGeneralAutofillEnabled=false;
        w.DownloadStarting+=(s,e)=>e.Cancel=true;
        w.PermissionRequested+=(s,e)=>e.State=CoreWebView2PermissionState.Deny;
        w.LaunchingExternalUriScheme+=(s,e)=>e.Cancel=true;
        w.ContainsFullScreenElementChanged+=(s,e)=>{if(i==4&&CurrentReader(i,v))FullScreen(w.ContainsFullScreenElement);};
        if(i==4)ConnectService(page,w);
        else{
            if(i==3){
                TrackRanking(w);
                w.DOMContentLoaded+=(s,e)=>{
                    string address=nav.RecoverArticle;
                    if(address==""||nav.Number!=e.NavigationId)return;
                    nav.RecoverArticle="";
                    if(CurrentReader(i,v)&&address==w.Source&&!resolving)
                        RecoverButtons(page,w,address,tabTicket,nav.Visit,jumpId);
                };
            }
            w.NewWindowRequested+=(s,e)=>{
                e.Handled=true;
                if(e.IsUserInitiated)OpenDirectoryPopup(page,w,e.Uri,false);
            };
            AttachLinkMenu(w,()=>CurrentReader(i,v)?page:null,uri=>DirectoryPopupEligible(i,uri),
                (source,uri,background)=>OpenDirectoryPopup(source,w,uri,background));
            bool attempted=false;
            string requested="";
            w.NavigationStarting+=(s,e)=>{
                bool visible=CurrentReader(i,v);
                Uri next=WebAddress(e.Uri);
                bool history=ArticleUrl(i,e.Uri)&&!e.IsRedirected&&
                    (e.NavigationKind==CoreWebView2NavigationKind.BackOrForward||e.NavigationKind==CoreWebView2NavigationKind.Reload);
                bool moved=e.IsRedirected&&ArticleUrl(i,requested)&&ArticleUrl(i,e.Uri);
                // Do not let a new background list bypass the ordinary article
                // interception by redirecting into a detail route before selection.
                e.Cancel=visible?!history&&!moved&&Intercept(i,e.Uri,e.IsUserInitiated):
                    next==null||next.Host!=tabHosts[i]||page.BackgroundOpen&&DetailPath(i,next);
                RecordRoute(page,visible?Intent.None:Intent.Hidden,e.Cancel?Place.Denied:Place.Browse,next);
                if(e.Cancel)return;
                if(nav.RecoverArticle!=e.Uri||history)nav.RecoverArticle="";
                nav.Visit++;nav.Number=e.NavigationId;
                requested=e.Uri;attempted=nav.Retry==requested;nav.Retry="";
                if(visible){AbortJump();TabHint(IlamaLanguage.T("{0}　・　読み込み中…",tabHosts[i]));}
            };
            w.NavigationCompleted+=(s,e)=>{
                if(closed||e.NavigationId!=nav.Number||e.WebErrorStatus==CoreWebView2WebErrorStatus.OperationCanceled)return;
                bool ok=e.IsSuccess&&e.HttpStatusCode<400;
                RecordResult(page,ok,e.HttpStatusCode);
                if(!CurrentReader(i,v)||resolving||w.Source=="about:blank")return;
                if(!attempted&&(e.HttpStatusCode==502||e.HttpStatusCode==503||e.HttpStatusCode==504)&&
                    requested==w.Source&&requested==TabRoot(i)){
                    RetryList(i,w,requested,nav.Visit,tabTicket,e.HttpStatusCode);return;
                }
                TabHint(ok?ReadyHint(i,w.Source):IlamaLanguage.T("{0}　・　読み込みに失敗しました {1}　再読込してください",tabHosts[i],e.HttpStatusCode>0?"  HTTP "+e.HttpStatusCode:""));
            };
        }
        w.HistoryChanged+=(s,e)=>{if(CurrentReader(i,v))TabHint(tabInfo.Text);};
        await InstallShield(w,env);
        if(i==4){ObserveFanbox(w,true);w.WebResourceResponseReceived+=ReadViewedPost;}
        if(i<4){
            AttachReaderResources(w,env,page);
            await w.AddScriptToExecuteOnDocumentCreatedAsync(File.ReadAllText(Path.Combine(assets,"reader.js")));
        }
    }
    class DirectResult {public int id{get;set;} public string url{get;set;} public int count{get;set;} }
    // Read only viewing links from the visible article, once per failed lookup.
    // Never follow a result after leaving the tab, cancelling or starting another lookup.
    async void RecoverButtons(PageTab page,CoreWebView2 w,string address,int ticket,int visit,int selection){
        try{
            string jsonLinks=await w.ExecuteScriptAsync(@"(()=>{
              const root=document.querySelector('main article');
              if(!root)return [];
              const links=[...root.querySelectorAll('.post_content a.swell-block-button__link[href]')]
                .filter(a=>!a.closest('aside,footer,.ad-area,.related-posts,.p-blogCard,.p-blogParts'))
                .map(a=>a.getAttribute('href').trim());
              return links.length<=32&&links.every(s=>s.length<=1800)?links:[]
            })()");
            if(closed||ticket!=tabTicket||activePage!=page||visit!=page.Nav.Visit||
               selection!=jumpId||resolving||address!=w.Source)return;
            var links=json.Deserialize<string[]>(jsonLinks);
            if(links==null||links.Length==0||links.Length>32||links.Any(x=>x==null||x.Length>1800))return;
            NoteRoute(page,IlamaLanguage.T("掲載記事のボタンを再確認"));
            ResolveTile(address,links);
        }catch(Exception){if(!closed&&pages.Contains(page))NoteRoute(page,IlamaLanguage.T("掲載記事のボタンを確認できませんでした"));}
    }
    void ResolveTile(string url,string[] buttons=null){
        if(!ArticleUrl(tabIndex,url)||!KnownPage(url))return;
        activePage.Nav.RecoverArticle="";
        AbortJump();jumpUrl=url;resolving=true;
        TabHint(IlamaLanguage.T("再生先を確認しています…"));
        WaitForArticle(jumpId);
        Post(new {tabLookup=jumpId,index=tabIndex,path=new Uri(url).AbsolutePath,buttons=buttons});
    }
    async void WaitForArticle(int id){
        await Task.Delay(5500);
        if(closed||id!=jumpId||!resolving)return;
        TabHint(IlamaLanguage.T("配信元の応答を待っています…"));
        await Task.Delay(65000);
        if(closed||id!=jumpId||!resolving)return;
        if(ArticleUrl(tabIndex,jumpUrl)){LoadArticle(true);return;}
        string pending=jumpUrl;AbortJump();jumpUrl=pending;
        TabHint(IlamaLanguage.T("時間内に応答がありません。再試行できます"));
    }
    void ReadDirect(int id,int code,string body,string canonical=null){
        if(id!=jumpId||!resolving)return;
        if(code!=200||String.IsNullOrEmpty(body)){
            resolving=false;
            if(code!=429&&ArticleUrl(tabIndex,jumpUrl)){LoadArticle(true);return;}
            TabHint(code==429?IlamaLanguage.T("アクセス集中　時間を置いて再試行してください"):IlamaLanguage.T("掲載記事を取得できませんでした{0}",code>0?"  HTTP "+code:""));
            return;
        }
        Post(new {tabLookup=id,index=tabIndex,path=new Uri(jumpUrl).AbsolutePath,canonical=canonical,html=body});
    }
    void FollowTile(DirectResult r){
        if(r.count<0){
            ReadCatalog(json.Serialize(new {id=-r.id,url=jumpUrl}),true);
            return;
        }
        resolving=false;
        bool iwara=r.url!=null&&Regex.IsMatch(r.url,@"\Ahttps://www\.iwara\.tv/video/[A-Za-z0-9_-]{3,100}\z");
        if(r.count!=1||!iwara&&!OutsideVideo(r.url)){
            if(ArticleUrl(tabIndex,jumpUrl)){LoadArticle(r.count==0);return;}
            TabHint(r.count>1?IlamaLanguage.T("配信先が複数あります。掲載記事で選択してください"):IlamaLanguage.T("再生先を特定できません。掲載記事を確認してください"));return;
        }
        int origin=tabIndex;
        if(iwara){
            string article=jumpUrl;
            Navigate(r.url);
            sourceArticle=article;sourceVideo=KeyOf(r.url);
            ShowPart(playerArticle,ArticleUrl(origin,article));
            returnIndex=origin;tabReturn.Content=IlamaLanguage.T("掲載元へ");tabReturn.ToolTip=tabNames[origin];ShowPart(tabReturn,true);
            Post(new {catalogOpened=r.url});
        }else OpenTab(4,r.url);
    }
}
