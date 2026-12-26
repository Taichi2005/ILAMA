using System.Windows;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

partial class Luma {
    // Public documents only. No browser cookies, credentials or shell. Check every redirect.
    readonly Dictionary<int,CancellationTokenSource> catalogRequests=new Dictionary<int,CancellationTokenSource>();
    static bool CatalogUrl(string url){
        if(String.IsNullOrEmpty(url)||url.Length>3000)return false;
        return Regex.IsMatch(url,@"\Ahttps://(?:(?:sinsimmd|ero-mmd)\.com/wp-json/wp/v2/(?:posts|tags|works|series|creator|motion|mainthem|posteddate)|(?:erommdtube|oreno3d)\.com/(?:search|tags|(?:movies|tag-groups|tags|characters|origins|authors)/[0-9]{1,10})?)(?:\?[a-zA-Z0-9_%=+&.,~-]+)?\z");
    }
    static bool KnownPage(string url){
        return !String.IsNullOrEmpty(url)&&url.Length<=1800&&Regex.IsMatch(url,@"\Ahttps://(?:iwara\.ai/video/[a-zA-Z0-9_-]+|www\.youtube\.com/watch\?v=[A-Za-z0-9_-]{11}|www\.nicovideo\.jp/watch/(?:sm|so|nm)[0-9]{1,12}|(?:www\.)?fantia\.jp/posts/\d+|[a-z0-9-]+\.fanbox\.cc/posts/\d+|(?:www\.)?hentaianimezone\.com/\d+-[\w.%-]+/?|(?:sinsimmd|ero-mmd)\.com/[\w.%-]+/?|(?:erommdtube|oreno3d)\.com/movies/\d+)\z");
    }
    void OpenCatalogLink(string url){
        if(IlamaLanguage.Isolated)return;
        if(!KnownPage(url)&&!(tabIndex==4&&inClub&&PlansUrl!=""&&url==PlansUrl))return;
        if(active.proxy!=""&&MessageBox.Show(this,IlamaLanguage.T("既定ブラウザには ILAMA のプロキシ設定が適用されません。開きますか？\n{0}",url),IlamaLanguage.T("外部リンク"),MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
        try{Process.Start(new ProcessStartInfo(url){UseShellExecute=true});Post(new {catalogOpened=url});}
        catch{Post(new {note=IlamaLanguage.T("既定ブラウザを開けませんでした")});}
    }
    class CatalogRequest { public int id{get;set;} public string url{get;set;} }
    static bool ArticleUrl(int i,string url){
        if(i<0||i>=4||String.IsNullOrEmpty(url)||url.Length>1800||!url.StartsWith(TabRoot(i),StringComparison.Ordinal))return false;
        string path=url.Substring(TabRoot(i).Length);
        if(i==0)return Regex.IsMatch(path,@"\Ablog-entry-[0-9]{1,10}\.html\z");
        if(i==3)return Regex.IsMatch(path,@"\A(?:[A-Za-z0-9_-]|%[A-Fa-f0-9]{2})+/?\z");
        return Regex.IsMatch(path,@"\Amovies/[0-9]{1,10}/?\z");
    }
    int ActiveCatalogCount(){
        int n=0;
        foreach(var r in catalogRequests.Values)if(!r.IsCancellationRequested)n++;
        return n;
    }
    void StopCatalog(){
        StopOfficialSearch();
        foreach(var pair in catalogRequests)if(closed||pair.Key>0)pair.Value.Cancel();
    }
    async void ReadCatalog(string request,bool direct=false){
        var q=json.Deserialize<CatalogRequest>(request);
        if(q==null||catalogRequests.ContainsKey(q.id))return;
        if(IlamaLanguage.Isolated){if(!direct)Post(new {catalogReply=q.id,status=0});return;}
        if(direct){
            if(q.id>=0||q.id!=-jumpId||!KnownPage(q.url)||tabIndex<0||tabIndex>=4||!q.url.StartsWith(TabRoot(tabIndex),StringComparison.Ordinal))return;
        }else if(q.id<=0||!CatalogUrl(q.url)||ActiveCatalogCount()>=8){Post(new {catalogReply=q.id,status=0});return;}
        var token=new CancellationTokenSource();
        catalogRequests.Add(q.id,token);
        var routes=active.proxy.Split('\n');
        int status=0,totalPages=0;
        bool wp=!direct&&q.url.Contains("/wp-json/wp/v2/posts?");
        string body=null;
        int source=tabIndex;
        bool archive=direct&&ArticleUrl(source,q.url);
        string format=archive?"\\n%{http_code}%{redirect_url}":wp?"\\n%{http_code}|%header{x-wp-totalpages}":"%{http_code}";
        string address=q.url;
        try{
            await Task.Run(()=>{
                var timer=Stopwatch.StartNew();
                bool again=direct;
                var visited=new HashSet<string>(StringComparer.Ordinal){address};
                for(int index=0;index<routes.Length;index++){
                    string route=routes[index];
                    if(token.IsCancellationRequested||timer.Elapsed.TotalSeconds>(archive?65:25))break;
                    int seconds=direct?Math.Max(1,66-(int)timer.Elapsed.TotalSeconds):18;
                    var proxy=Regex.Replace(route,"^socks5:","socks5h:",RegexOptions.IgnoreCase);
                    var info=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"curl.exe"),
                        "-q -s --proto =https --compressed --connect-timeout 5 --max-time "+seconds+" --max-filesize 4194304 "+
                        (route.Length>0?"--noproxy \"\" --proxy \""+proxy+"\" ":"")+
                        "--write-out \""+format+"\" --url \""+address+"\""){
                        UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,StandardOutputEncoding=Encoding.UTF8
                    };
                    using(var p=Process.Start(info))
                    using(token.Token.Register(()=>{try{p.Kill();}catch{}})){
                        string data=p.StandardOutput.ReadToEnd();
                        p.WaitForExit();
                        if(p.ExitCode!=0||data.Length<3)continue;
                        int end=(archive||wp)?data.LastIndexOf('\n'):data.Length-3;
                        if(end<0||end+((archive||wp)?4:3)>data.Length)break;
                        int codeAt=end+((archive||wp)?1:0);
                        status=Int32.Parse(data.Substring(codeAt,3));
                        // Do not enable curl -L. Validate each public article hop before making a request.
                        if(archive&&(status==301||status==302||status==303||status==307||status==308)){
                            string next=data.Substring(codeAt+3);
                            if(!ArticleUrl(source,next)||visited.Count>=3||!visited.Add(next))break;
                            address=next;index--;continue;
                        }
                        if(again&&(status==502||status==503||status==504)&&timer.Elapsed.TotalSeconds<16){
                            again=false;
                            if(token.Token.WaitHandle.WaitOne(6000))return;
                            index--;continue;
                        }
                        if(wp&&data.Length>codeAt+4)Int32.TryParse(data.Substring(codeAt+4),out totalPages);
                        if(status==200)body=data.Substring(0,end);
                        break;
                    }
                }
            });
        }catch(Exception){status=0;}
        finally{
            catalogRequests.Remove(q.id);
            if(!closed&&!token.IsCancellationRequested&&direct)ReadDirect(-q.id,status,body,archive?new Uri(address).AbsolutePath:null);
            if(!closed&&!direct)Post(new {catalogReply=q.id,status=status,body=body,totalPages=totalPages});
            token.Dispose();
        }
    }
}
