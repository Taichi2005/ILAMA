using System;
using System.Text.RegularExpressions;
using Microsoft.Web.WebView2.Core;
partial class Luma {
    static bool ReaderAsset(int i,Uri u,CoreWebView2WebResourceContext type){
        if(type==CoreWebView2WebResourceContext.Ping)return false;
        string h=u.Host,path=u.AbsolutePath;
        if(h==tabHosts[i]||h=="www."+tabHosts[i])return true;
        if(type==CoreWebView2WebResourceContext.Image){
            if((i==1||i==2)&&(h=="oreno3d.com"||h=="erommdtube.com")&&path.StartsWith("/storage/"))return true;
            if(h=="i.iwara.tv"||h=="i.ytimg.com"||h=="secure.gravatar.com"||Regex.IsMatch(h,@"^i[0-3]\.wp\.com$"))return true;
        }
        bool style=type==CoreWebView2WebResourceContext.Stylesheet;
        bool font=type==CoreWebView2WebResourceContext.Font;
        bool script=type==CoreWebView2WebResourceContext.Script;
        if((style&&h=="fonts.googleapis.com")||(font&&h=="fonts.gstatic.com"))return true;
        if(!script&&!style&&!font)return false;
        if(script&&h=="code.jquery.com"&&Regex.IsMatch(path,@"^/jquery-[0-9.]+(?:min\.)?js$"))return true;
        if(h=="cdnjs.cloudflare.com")return path.StartsWith("/ajax/libs/");
        if(h=="cdn.jsdelivr.net")return path.StartsWith("/npm/");
        if(h=="unpkg.com")return Regex.IsMatch(path,@"^/(flickity|swiper|axios|vue|jquery)(@[^/]+)?/");
        return h=="ajax.googleapis.com"&&path.StartsWith("/ajax/libs/");
    }

    // Top-level navigations have their own policy. Restrict only frames and
    // subresources here; do not synthesize a second response to the same request.
    void AttachReaderResources(CoreWebView2 w,CoreWebView2Environment env,PageTab owner){
        int i=owner.Kind;
        w.FrameNavigationStarting+=(s,e)=>{
            Uri child;
            if(e.Uri!="about:blank"&&(!WebPage(e.Uri,out child)||child.Host!=tabHosts[i]))e.Cancel=true;
        };
        w.AddWebResourceRequestedFilter("*",CoreWebView2WebResourceContext.All);
        w.WebResourceRequested+=(s,e)=>{
            if(e.Response!=null||e.ResourceContext==CoreWebView2WebResourceContext.Document)return;
            Uri u;string url=e.Request.Uri;
            if(!WebPage(url,out u)){
                if(!url.StartsWith("http:",StringComparison.OrdinalIgnoreCase))return;
            }else if(ReaderAsset(i,u,e.ResourceContext))return;
            e.Response=env.CreateWebResourceResponse(null,204,"No Content","Cache-Control: no-store\r\n");
            limitedResources++;
        };
    }
}
