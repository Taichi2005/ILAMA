using System;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;
partial class Luma {
    long blocked;
    // Only matching requests cross into the app. Never log user URLs.
    static readonly string[] BlockRoutes={
        "service.iwara.tv/z/", "service.iwara.tv/www/delivery/",
        "service.iwara.shop/", "for-iwara-tools.tyamahori.com/size/",
        "www.googletagmanager.com/", "www.google-analytics.com/", "analytics.google.com/",
        "region1.google-analytics.com/", "stats.g.doubleclick.net/", "googleads.g.doubleclick.net/",
        "pagead2.googlesyndication.com/", "securepubads.g.doubleclick.net/",
        "static.cloudflareinsights.com/beacon", "cloudflareinsights.com/cdn-cgi/rum",
        "www.iwara.tv/cdn-cgi/rum", "iwara.tv/cdn-cgi/rum"
    };
    static bool IsBlocked(string url){
        foreach(var route in BlockRoutes)
            if(url.StartsWith("https://"+route,StringComparison.Ordinal))return true;
        return false;
    }
    bool MatchRequest(string url){
        // Hot paths for the site's own thumbnail grid and playback APIs.
        if(url.StartsWith("https://i.iwara.tv/",StringComparison.Ordinal)||
           url.StartsWith("https://api.iwara.tv/",StringComparison.Ordinal))return false;
        if(IsBlocked(url))return true;
        if(rules.version==0)return false;
        Uri u;
        return Uri.TryCreate(url,UriKind.Absolute,out u)&&u.Scheme=="https"&&rules.Match(u.Host);
    }
    bool FilterResource(string address,CoreWebView2WebResourceContext context){
        if(context==CoreWebView2WebResourceContext.Document||context==CoreWebView2WebResourceContext.Media)return false;
        return MatchRequest(address);
    }
    async Task InstallShield(CoreWebView2 w,CoreWebView2Environment env){
        if(active.allowAds)return;
        w.FrameNavigationStarting+=(s,e)=>{
            if(e.Uri!="about:blank"&&MatchRequest(e.Uri)){e.Cancel=true;blocked++;}
        };
        w.WebResourceRequested+=(s,e)=>{
            if(!FilterResource(e.Request.Uri,e.ResourceContext))return;
            e.Response=env.CreateWebResourceResponse(null,204,"No Content",
                "Cache-Control: no-store\r\nAccess-Control-Allow-Origin: *\r\n");
            blocked++;
        };
        // WebView2 excludes audio/video range requests from the general lookup.
        if(!active.noUpdates){
            foreach(var context in new[]{CoreWebView2WebResourceContext.Script,CoreWebView2WebResourceContext.Stylesheet,
                CoreWebView2WebResourceContext.Image,CoreWebView2WebResourceContext.XmlHttpRequest,
                CoreWebView2WebResourceContext.Fetch,CoreWebView2WebResourceContext.Ping}){
                try{w.AddWebResourceRequestedFilter("https://*",context,CoreWebView2WebResourceRequestSourceKinds.All);}
                catch(NotImplementedException){w.AddWebResourceRequestedFilter("https://*",context);}
            }
        }
        foreach(string route in BlockRoutes){
            string pattern="https://"+route+"*";
            try{w.AddWebResourceRequestedFilter(pattern,CoreWebView2WebResourceContext.All,CoreWebView2WebResourceRequestSourceKinds.All);}
            catch(NotImplementedException){w.AddWebResourceRequestedFilter(pattern,CoreWebView2WebResourceContext.All);}
        }
        await w.AddScriptToExecuteOnDocumentCreatedAsync(@"(()=>{
          if(self!==top||!['iwara.tv','www.iwara.tv'].includes(location.hostname))return;
          const mount=()=>{
            const css=document.createElement('style');
            css.id='ilama-clean';
            css.textContent=`
              iframe[src^='https://service.iwara.shop/'],
              iframe[src^='https://for-iwara-tools.tyamahori.com/size/'],
              .contentBlock:has(> .contentBlock__content img[src^='https://service.iwara.tv/www/delivery/']),
              .contentBlock:has(> .contentBlock__content iframe[src^='https://service.iwara.shop/']),
              .contentBlock:has(> .contentBlock__content iframe[src^='https://for-iwara-tools.tyamahori.com/size/'])
              {display:none!important}`;
            document.head.append(css)
          };
          if(document.head)mount();else document.addEventListener('DOMContentLoaded',mount,{once:true})
        })()");
    }
}
