using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

// No WebView dependencies. The same decision is used before a navigation,
// for popups, in a hidden tab and for history changes inside a document.
partial class Luma {
    enum Place { Work, Browse, Account, Club, Denied }
    [Flags] enum Intent { None=0, User=1, Redirect=2, History=4, Popup=8, SameDocument=16, Hidden=32 }
    sealed class Journey {
        public Place Current,Committed;
        public string Club="",ConfirmedClub="";
        public int Visit;
        public ulong Number;
        public bool Loading,Age,PendingAge;
        public string BlockedHint="";
        public string Retry="";
        public string ArticlePass="",Jump="",RecoverArticle="";
        public bool Resolving;
        public void Start(ulong number,Place target,Uri to){
            Number=number;Loading=true;Visit++;
            PendingAge=false;BlockedHint="";
            Apply(target,to);
        }
        public void Apply(Place target,Uri to){
            Current=target;
            if(target==Place.Club){
                string id=ClubNumber(to);
                if(id!="")Club=id;
            }
            if(!Loading){Committed=Current;ConfirmedClub=Club;}
        }
        public void RememberClub(string id){Club=id;if(!Loading)ConfirmedClub=id;}
        public bool Finish(ulong number,bool success){
            if(!Loading||number!=Number)return false;
            Loading=false;
            if(success){Committed=Current;ConfirmedClub=Club;}
            else{Current=Committed;Club=ConfirmedClub;}
            return true;
        }
    }
    sealed class ServiceSpec {
        public string Entry;
        public string[] Accounts;
        public string[] Origins;
        public bool Federation;
        public ServiceSpec(string entry,string[] accounts,string[] origins,bool federation=false){
            Entry=entry;Accounts=accounts;Origins=origins;Federation=federation;
        }
    }
    static readonly string[] none=new string[0];
    static readonly Dictionary<string,ServiceSpec> services=new Dictionary<string,ServiceSpec>{
        {"fanbox.cc",new ServiceSpec(@"^/(login|signin|auth|oauth|callback)(/|$)",new[]{"accounts.pixiv.net"},new[]{"www.fanbox.cc"},true)},
        {"fantia.jp",new ServiceSpec(@"^/(sessions|users/sign_in|passwords?|auth|two_factor|login|account_verifications|email_authentications)(/|$)",none,none,true)},
        {"nicovideo.jp",new ServiceSpec(@"^/(login|signin|auth)(/|$)",new[]{"account.nicovideo.jp"},new[]{"www.nicovideo.jp","ch.nicovideo.jp","live.nicovideo.jp","seiga.nicovideo.jp","com.nicovideo.jp"},true)},
        {"youtube.com",new ServiceSpec(@"^/(signin|signin_passive)(/|$)",new[]{"accounts.google.com"},new[]{"m.youtube.com","youtube.com","www.youtube.com"})},
        {"iwara.ai",new ServiceSpec(@"^/(login|wp-login\.php|signin|auth)(/|$)",none,new[]{"www.iwara.ai","iwara.ai"},true)},
        {"hentaianimezone.com",new ServiceSpec(@"^/(login|wp-login\.php|signin|auth)(/|$)",none,new[]{"www.hentaianimezone.com","hentaianimezone.com"})}
    };
    static bool SecureOrigin(Uri u){
        return u!=null&&u.IsAbsoluteUri&&u.Scheme=="https"&&u.IsDefaultPort&&u.UserInfo==""&&u.HostNameType==UriHostNameType.Dns;
    }
    static bool ServiceHost(Uri work,Uri next){
        ServiceSpec policy;
        if(!SecureOrigin(next)||!services.TryGetValue(ShadeKey(work.Host),out policy))return false;
        return next.Host==work.Host||Array.IndexOf(policy.Origins,next.Host)>=0;
    }
    static bool Federated(Uri u){
        switch(u.Host){
          case "accounts.google.com":case "appleid.apple.com":case "access.line.me":return true;
          case "twitter.com":case "x.com":case "api.twitter.com":case "api.x.com":
            return Regex.IsMatch(u.AbsolutePath,@"^/(oauth2?|i/(flow|oauth2)|login|sessions)(/|$)");
          case "discord.com":return Regex.IsMatch(u.AbsolutePath,@"^/(api/oauth2|oauth2|login)(/|$)");
          default:return false;
        }
    }
    static bool LoginRoute(Uri work,Uri next,bool active){
        ServiceSpec spec;
        string key=ShadeKey(work.Host);
        if(!SecureOrigin(next)||!services.TryGetValue(key,out spec))return false;
        var path=next.AbsolutePath;
        if(ServiceHost(work,next)){
            if(!Regex.IsMatch(path,spec.Entry))return false;
            return active||Regex.IsMatch(path,@"^/(?:login|signin|wp-login\.php|sessions/signin|users/sign_in)/?$");
        }
        if(Array.IndexOf(spec.Accounts,next.Host)>=0)
            return active||Regex.IsMatch(path,@"^/(?:login/?$|ServiceLogin/?$|(?:v3/)?signin(?:/|$))");
        if(!active)return false;
        if(key=="fanbox.cc"){
            if(next.Host=="oauth.secure.pixiv.net")return Regex.IsMatch(path,@"^/(?:v[0-9]+/)?auth(/|$)");
            if(next.Host=="www.pixiv.net")return Regex.IsMatch(path,@"^/(?:auth|oauth)(/|$)");
        }
        return spec.Federation&&Federated(next);
    }
    static bool RestrictedPath(Uri u){
        return Regex.IsMatch(u.AbsolutePath,@"^/(?:[a-z]{2}(?:-[a-z]{2,4})?/)?(?:out|external|jump|advert|ads?|track|click|(?:auth/|sessions/)?(?:logout|signout))(?:[./_-]|$)",RegexOptions.IgnoreCase);
    }
    static Place Decide(PageTab tab,Uri from,Uri to,Intent intent){
        if(tab==null||tab.Kind!=4||!SecureOrigin(to))return Place.Denied;
        var work=new Uri(tab.Address);
        var state=tab.Nav;
        bool user=(intent&Intent.User)!=0,redirect=(intent&Intent.Redirect)!=0;
        bool history=(intent&Intent.History)!=0,spa=(intent&Intent.SameDocument)!=0;
        bool popup=(intent&Intent.Popup)!=0,hidden=(intent&Intent.Hidden)!=0;
        bool login=state.Current==Place.Account;
        if(popup&&(!user||hidden))return Place.Denied;
        if(SameWatch(work,to))return Place.Work;
        bool fanbox=ShadeKey(work.Host)=="fanbox.cc";
        bool first=ServiceHost(work,to);
        bool local=ServiceHost(work,from);
        if(!login&&state.Current==Place.Browse&&fanbox&&SecureOrigin(from)
            &&Regex.IsMatch(from.Host,@"^[a-z0-9-]+\.fanbox\.cc$")){
            local=true;
            if(to.Host==from.Host)first=true;
        }
        if(first&&RestrictedPath(to))return Place.Denied;
        if(work.Host=="fantia.jp"&&first){
            var plan=ClubRoute(tab,from,to,intent);
            if(plan.HasValue)return plan.Value;
        }
        if(LoginRoute(work,to,login)){
            if(login)return Place.Account;
            if(!local||hidden)return Place.Denied;
            if(user&&!redirect||spa||history||state.Current==Place.Club&&first)return Place.Account;
            return Place.Denied;
        }
        if(!first){
            // An explicit creator link during ordinary browsing is not an
            // authorization return. Do not extend this to auth or redirects.
            if(!login&&local&&user&&!hidden&&!redirect&&fanbox&&
               Regex.IsMatch(to.Host,@"^[a-z0-9-]+\.fanbox\.cc$")&&!RestrictedPath(to))return Place.Browse;
            return Place.Denied;
        }
        if(!login&&LoginRoute(work,to,true)&&!history)return Place.Denied;
        // End the account flow on return to a normal first-party page.
        // WebView2 Source can still refer to the provider during redirects.
        // Both endpoints must already be trusted by the same service. A
        // script, a redirect and a link can all be legitimate site navigation.
        // Popups, accounts, restricted paths and club actions were checked above.
        return login||local||state.Current==Place.Browse&&redirect?Place.Browse:Place.Denied;
    }
}
