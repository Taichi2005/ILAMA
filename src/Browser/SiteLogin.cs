using System;
using System.Text.RegularExpressions;
using Microsoft.Web.WebView2.Core;
partial class Luma {
    // These accessors are for the selected toolbar. Background events always receive their owner.
    bool signingIn {get{return activePage!=null&&activePage.Login;}}
    bool servicePage {get{return activePage!=null&&activePage.Service;}}
    bool inClub {get{return activePage!=null&&activePage.Nav.Current==Place.Club;}}
    string clubId {get{return activePage==null?"":activePage.Nav.Club;}}
    string watchUrl {get{return activePage==null||activePage.Kind!=4?"":activePage.Address;}}
    int postVisit {get{return activePage==null?-1:activePage.Nav.Visit;}}
    bool ageAttempted {get{return activePage!=null&&activePage.Nav.Age;}set{if(activePage!=null)activePage.Nav.Age=value;}}
    bool ageClickPending {get{return activePage!=null&&activePage.Nav.PendingAge;}set{if(activePage!=null)activePage.Nav.PendingAge=value;}}
    CoreWebView2Frame hostedPlayer {get{return activePage==null?null:activePage.Embed;}set{if(activePage!=null)activePage.Embed=value;}}
    string sourceArticle {get{return activePage==null?"":activePage.Article;}set{if(activePage!=null)activePage.Article=value;}}
    string sourceVideo {get{return activePage==null?"":activePage.Video;}set{if(activePage!=null)activePage.Video=value;}}
    string jumpUrl {get{return activePage==null?"":activePage.Nav.Jump;}set{if(activePage!=null)activePage.Nav.Jump=value;}}
    string articlePass {get{return activePage==null?"":activePage.Nav.ArticlePass;}set{if(activePage!=null)activePage.Nav.ArticlePass=value;}}
    bool resolving {get{return activePage!=null&&activePage.Nav.Resolving;}set{if(activePage!=null)activePage.Nav.Resolving=value;}}
    static bool FanboxPostAlias(Uri work,Uri next){
        if(!SecureOrigin(next)||!work.Host.EndsWith(".fanbox.cc",StringComparison.Ordinal))return false;
        string path=Regex.Replace(next.AbsolutePath.TrimEnd('/'),@"^/[a-z]{2}(?:-[a-zA-Z]{2,4})?/","/");
        string post=work.AbsolutePath.TrimEnd('/');
        if(next.Host==work.Host)return path==post;
        if(next.Host!="www.fanbox.cc")return false;
        var name=work.Host.Substring(0,work.Host.Length-".fanbox.cc".Length);
        return path.Equals("/@"+name+post,StringComparison.OrdinalIgnoreCase);
    }
    void ReturnToWork(){
        if(tabIndex==4&&OutsideVideo(watchUrl))OpenTab(4,watchUrl);
    }
    void ShowLocation(PageTab page,CoreWebView2 w,bool ok){
        if(activePage!=page||closed)return;
        Uri address;
        string host=WebPage(w.Source,out address)?address.Host:new Uri(page.Address).Host;
        if(!ok){TabHint(IlamaLanguage.T("{0}　・　ページを開けませんでした。再読み込みをお試しください",host));return;}
        if(page.Nav.BlockedHint!=""){TabHint(page.Nav.BlockedHint);return;}
        switch(page.Nav.Current){
            case Place.Account:TabHint(IlamaLanguage.T("{0}　・　ログイン後は「作品に戻る」",host));break;
            case Place.Club:TabHint(IlamaLanguage.T("{0}　・　ファンクラブ",host));break;
            case Place.Browse:TabHint(IlamaLanguage.T("{0}　・　サイト内を閲覧中",host));break;
            default:TabHint(IlamaLanguage.T("{0}　・　配信元のページ",host));break;
        }
    }
    void Refused(PageTab page,Uri to){
        var label=to==null?IlamaLanguage.T("対象外のリンク"):to.Host;
        page.Nav.BlockedHint=page.Login?IlamaLanguage.T("ログイン中の移動を停止しました　・　移動先 {0}　・　「一覧」からブラウザ診断を開けます",label):IlamaLanguage.T("ページ移動を停止しました　・　移動先 {0}　・　「一覧」からブラウザ診断を開けます",label);
        if(activePage==page&&!closed)TabHint(page.Nav.BlockedHint);
    }
    static Uri WebAddress(string value){
        Uri u;return WebPage(value,out u)?u:null;
    }
    // Reuse the same per-service behavior on first load and when a tab resumes.
    async void WorkReady(PageTab page,CoreWebView2 w,bool resumeTab){
        if(activePage!=page||page.Nav.Current!=Place.Work||page.Nav.Loading)return;
        switch(ShadeKey(new Uri(page.Address).Host)){
            case "iwara.ai":AiPrompt(w,tabTicket,postVisit);break;
            case "fantia.jp":
                if(resumeTab)FantiaPrompt(w);
                await FindClub(w,tabTicket,postVisit);
                break;
        }
    }
    void ConnectService(PageTab page,CoreWebView2 w){
        var nav=page.Nav;
        w.NewWindowRequested+=(s,e)=>{
            e.Handled=true;
            if(closed||!pages.Contains(page))return;
            var dest=WebAddress(e.Uri);
            var action=Intent.Popup|(e.IsUserInitiated?Intent.User:Intent.None)|(activePage==page?Intent.None:Intent.Hidden);
            var result=Decide(page,WebAddress(w.Source),dest,action);
            RecordRoute(page,action,result,dest);
            if(result==Place.Denied){if(e.IsUserInitiated)Refused(page,dest);return;}
            int visit=nav.Visit;
            Dispatcher.BeginInvoke(new Action(()=>{
                if(!closed&&activePage==page&&visit==nav.Visit&&pages.Contains(page))w.Navigate(dest.AbsoluteUri);
            }));
        };
        w.NavigationStarting+=(s,e)=>{
            if(closed||!pages.Contains(page)){e.Cancel=true;return;}
            bool visible=activePage==page;
            bool history=e.NavigationKind==CoreWebView2NavigationKind.BackOrForward||e.NavigationKind==CoreWebView2NavigationKind.Reload;
            if(e.Uri=="about:blank"){
                e.Cancel=true;
                if(history&&visible&&page.Service)Dispatcher.BeginInvoke(new Action(()=>{if(activePage==page&&!closed)ReturnToWork();}));
                return;
            }
            var to=WebAddress(e.Uri);
            Intent action=(e.IsUserInitiated?Intent.User:Intent.None)|(history?Intent.History:Intent.None)|
                (e.IsRedirected?Intent.Redirect:Intent.None)|(visible?Intent.None:Intent.Hidden);
            Place dest=Decide(page,WebAddress(w.Source),to,action);
            RecordRoute(page,action,dest,to);
            if(dest==Place.Denied){
                e.Cancel=true;
                nav.Finish(e.NavigationId,false);
                w.Settings.AreDefaultScriptDialogsEnabled=nav.Current==Place.Club;
                Refused(page,to);return;
            }
            nav.Start(e.NavigationId,dest,to);
            w.Settings.AreDefaultScriptDialogsEnabled=dest==Place.Club;
            page.Embed=null;
            if(to.Host=="fantia.jp"&&to.AbsolutePath=="/age_confirmation/confirm")nav.Age=true;
            if(visible){
                ShowPart(frameToggle,false);TabHint(IlamaLanguage.T("{0}　・　読み込み中…",to.Host));
            }
        };
        w.NavigationCompleted+=(s,e)=>{
            if(closed||!pages.Contains(page))return;
            bool ok=e.IsSuccess&&e.HttpStatusCode<400;
            if(!nav.Finish(e.NavigationId,ok))return;
            w.Settings.AreDefaultScriptDialogsEnabled=nav.Current==Place.Club;
            RecordResult(page,ok,e.HttpStatusCode);
            if(activePage!=page||e.WebErrorStatus==CoreWebView2WebErrorStatus.OperationCanceled)return;
            ShowLocation(page,w,ok);
            if(!ok||nav.Current!=Place.Work)return;
            Post(new {catalogOpened=page.Address});
            WorkReady(page,w,false);
        };
        w.SourceChanged+=(s,e)=>{
            if(e.IsNewDocument||closed||!pages.Contains(page))return;
            Uri to=WebAddress(w.Source);
            var intent=Intent.SameDocument|(activePage!=page?Intent.Hidden:Intent.None);
            var dest=Decide(page,to,to,intent);
            RecordRoute(page,intent,dest,to);
            if(dest==Place.Denied)return;
            nav.BlockedHint="";nav.Apply(dest,to);w.Settings.AreDefaultScriptDialogsEnabled=dest==Place.Club;
            ShowLocation(page,w,true);
        };
        w.FrameCreated+=(s,e)=>WatchFrame(e.Frame,page.View);
        w.DOMContentLoaded+=(s,e)=>{if(activePage==page&&page.Address.StartsWith("https://fantia.jp/posts/"))FantiaPrompt(w);};
    }
}
