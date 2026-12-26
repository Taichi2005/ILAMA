using System;
using System.Text.RegularExpressions;
using System.Windows.Controls;
using Microsoft.Web.WebView2.Core;

partial class Luma {
    Button plansButton;
    bool InSubpage {get{return signingIn||inClub;}}
    string PlansUrl {get{return clubId==""?"":"https://fantia.jp/fanclubs/"+clubId+"/plans";}}
    static string ClubNumber(Uri u){
        if(u.Host!="fantia.jp")return "";
        return Regex.Match(u.AbsolutePath,@"\A/fanclubs/([0-9]{1,12})(?:/plans)?/?\z").Groups[1].Value;
    }
    // The toolbar links to the club listed by Fantia. It never submits a membership form.
    bool OnFantiaPost(){
        return activePage!=null&&tabIndex==4&&activePage.Nav.Current==Place.Work&&watchUrl.StartsWith("https://fantia.jp/posts/",StringComparison.Ordinal);
    }
    async System.Threading.Tasks.Task FindClub(CoreWebView2 w,int ticket,int visit){
        if(!OnFantiaPost()||clubId!="")return;
        try{
            var id=json.Deserialize<string>(await w.ExecuteScriptAsync(@"(()=>{
                if(location.origin!=='https://fantia.jp'||!/^\/posts\/\d+\/?$/.test(location.pathname))return '';
                const ids=new Set();
                for(const a of document.links){
                    if(a.origin!==location.origin||!a.getClientRects().length)continue;
                    const m=a.pathname.match(/^\/fanclubs\/(\d{1,12})\/plans\/?$/);
                    if(m)ids.add(m[1]);
                }
                return ids.size===1?[...ids][0]:''
            })()"));
            if(closed||ticket!=tabTicket||visit!=postVisit||!OnFantiaPost())return;
            if(!String.IsNullOrEmpty(id)&&Regex.IsMatch(id,@"\A[0-9]{1,12}\z"))activePage.Nav.RememberClub(id);
        }catch(ObjectDisposedException){}catch(InvalidOperationException){}catch(System.Runtime.InteropServices.COMException){}
    }
    async void OpenPlans(){
        if(tabIndex!=4||!watchUrl.StartsWith("https://fantia.jp/posts/"))return;
        var w=readers[4].CoreWebView2;
        int ticket=tabTicket,visit=postVisit;
        if(PlansUrl=="")await FindClub(w,ticket,visit);
        if(closed||ticket!=tabTicket||visit!=postVisit)return;
        if(PlansUrl==""){TabHint(IlamaLanguage.T("プランを特定できません。投稿内のリンクから選んでください"));return;}
        w.Navigate(PlansUrl);
    }
    // A club page, a submission and ordinary browsing have different rules.
    static Place? ClubRoute(PageTab page,Uri from,Uri next,Intent intent){
        var nav=page.Nav;
        string id=ClubNumber(next),path=next.AbsolutePath;
        bool user=(intent&Intent.User)!=0,popup=(intent&Intent.Popup)!=0;
        bool redirect=(intent&Intent.Redirect)!=0,history=(intent&Intent.History)!=0;
        bool local=from!=null&&from.Host=="fantia.jp";
        bool post=local&&SameWatch(new Uri(page.Address),from);
        bool club=nav.Current==Place.Club;
        if(path.StartsWith("/age_confirmation/"))
            return !popup&&post&&(user||nav.PendingAge)&&path=="/age_confirmation/confirm"&&next.Query==""&&next.Fragment==""?Place.Work:Place.Denied;
        if(id!=""){
            if(nav.Club!=""&&id!=nav.Club&&nav.Current!=Place.Browse)return Place.Denied;
            return user&&local||club&&(history||redirect||local&&path==from.AbsolutePath)||nav.Current==Place.Account&&redirect
                   ||(intent&Intent.SameDocument)!=0&&local?Place.Club:Place.Denied;
        }
        if(Regex.IsMatch(path,@"^/fanclubs/[0-9]+/plans/[^/]")){
            return !popup&&nav.Club!=""&&(club||post)&&local&&user&&!redirect&&
                Regex.IsMatch(path,@"\A/fanclubs/"+nav.Club+@"/plans/[0-9]{1,12}(?:/(?:add_to_cart|join|entry|confirm|apply))?/?\z")?Place.Club:Place.Denied;
        }
        if(Regex.IsMatch(path,@"^/(guest_cart|cart|carts|orders)(/|$)"))
            return !popup&&nav.Club!=""&&(club&&local||nav.Current==Place.Account&&redirect)?Place.Club:Place.Denied;
        return null;
    }
}
