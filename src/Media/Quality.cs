using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

partial class Luma {
    // Native-only. Never send a signed download URL to the library or the log.
    class Choice {
        public string id{get;set;} public string label{get;set;}
        public string url,view;
        public long bytes;
    }
    class MediaMeta {public string fileUrl{get;set;} public string id{get;set;} public string title{get;set;}}
    class SourcePair {public string download{get;set;} public string view{get;set;}}
    class Rendition {public string name{get;set;} public string quality{get;set;} public string size{get;set;} public SourcePair src{get;set;}}
    class SavePage {public string playing{get;set;} public bool allowed{get;set;} public bool blocked{get;set;} public string key{get;set;} public string title{get;set;} public string[][] links{get;set;}}
    readonly Dictionary<string,MediaMeta> media=new Dictionary<string,MediaMeta>();
    readonly Dictionary<string,Choice[]> variants=new Dictionary<string,Choice[]>();
    readonly WebView2CompositionControl transfer=new WebView2CompositionControl();
    // Only the still-pending permission/source check is tied to a player.
    // Once DownloadStarting owns the transfer or conversion, closing a
    // browser tab must not cancel the independent operation.
    WebView2CompositionControl pendingTransferOwner;
    void CancelPendingTransferForStash(PageTab page){
        if(page!=null&&pendingSave&&page.View!=null&&
            (pendingTransferOwner==page.View||pendingTransferOwner==null&&site==page.View))
            FailPending(IlamaLanguage.T("別のページに移動したため保存待ちを解除しました"));
    }
    Choice[] choices=new Choice[0];
    string choicesKey="",fileTitle="",saveNotice="";
    int lookup;
    static string DownloadUrl(string text){
        if(String.IsNullOrWhiteSpace(text)||text.Length>8192)return null;
        Uri u;
        if(!Uri.TryCreate(text.StartsWith("//")?"https:"+text:text,UriKind.Absolute,out u)||u.UserInfo!=""||u.Fragment!="")return null;
        return u.Scheme=="https"&&u.IsDefaultPort&&u.Host.EndsWith(".iwara.tv")&&!Safe(u.AbsoluteUri)&&u.Host!="api.iwara.tv"?u.AbsoluteUri:null;
    }
    static Choice MakeChoice(string name,string link,string size){
        string url=DownloadUrl(link);
        if(url==null)return null;
        var m=Regex.Match(name??"", @"(?i)(?:source|original|オリジナル|原画|原始|(?:[1-9]\d{2,3})p?|[248]k)\b");
        if(!m.Success)return null;
        string label=m.Value.ToLowerInvariant();
        if(Char.IsDigit(label[0])){
            if(label.EndsWith("k"))label=(Int32.Parse(label.Substring(0,1))*540)+"p";
            if(!label.EndsWith("p"))label+="p";
        }else label="Source";
        long n;long.TryParse(size,out n);
        return new Choice{id=Guid.NewGuid().ToString("N"),label=label,url=url,bytes=Math.Max(0,n)};
    }
    static string FileIdentity(string raw){
        Uri u;
        if(!Uri.TryCreate(raw,UriKind.Absolute,out u)||u.Scheme!="https"||!u.Host.EndsWith(".iwara.tv")||!u.IsDefaultPort||!u.AbsolutePath.StartsWith("/file/"))return "";
        return u.GetLeftPart(UriPartial.Path);
    }
    void ParseCatalogue(Uri uri,string text){
        if(uri.Host=="api.iwara.tv"&&KeyOf(uri.AbsoluteUri)!=""){
            var meta=json.Deserialize<MediaMeta>(text);
            string key=KeyOf(uri.AbsoluteUri);
            if(meta==null||"video/"+meta.id!=key||FileIdentity(meta.fileUrl)=="")return;
            if(media.Count>=48)media.Clear();
            media[key]=meta;
        }else{
            string file=FileIdentity(uri.AbsoluteUri);
            if(file=="")return;
            var rows=json.Deserialize<Rendition[]>(text);
            if(rows==null)return;
            var items=rows.Where(x=>x!=null&&x.src!=null).Select(x=>{var c=MakeChoice(x.name??x.quality,x.src.download,x.size);if(c!=null)c.view=DownloadUrl(x.src.view);return c;}).Where(x=>x!=null).ToArray();
            if(variants.Count>=48)variants.Clear();
            variants[file]=items;
        }
    }
    async void SeeCatalog(object sender,CoreWebView2WebResourceResponseReceivedEventArgs e){
        try{
            Uri u=new Uri(e.Request.Uri);
            if(e.Request.Method!="GET"||e.Response.StatusCode!=200||u.Scheme!="https")return;
            if(!(u.Host=="api.iwara.tv"&&Regex.IsMatch(u.AbsolutePath,@"^/video/[\w-]{3,100}/?$"))&&FileIdentity(u.AbsoluteUri)=="")return;

            using(var stream=await e.Response.GetContentAsync()){
                if(stream==null)return;
                using(var mem=new MemoryStream()){
                    var block=new byte[8192];int n;
                    while((n=await stream.ReadAsync(block,0,block.Length))>0){
                        if(mem.Length+n>1048576)return;
                        mem.Write(block,0,n);
                    }
                    ParseCatalogue(u,Encoding.UTF8.GetString(mem.ToArray()));
                }
            }
        }catch{}
    }
    const string savePageScript=@"(()=>{
        const shown=e=>e.getClientRects().length&&getComputedStyle(e).visibility!=='hidden';
        const actions=[...document.querySelectorAll('button,a,[role=button]')].filter(e=>shown(e)&&!e.disabled&&e.getAttribute('aria-disabled')!=='true'&&!e.closest('aside,footer,[class*=comment i],[class*=description i]'));
        const allowed=actions.some(b=>[b.innerText,b.title,b.getAttribute('aria-label')].some(t=>/^(download|ダウンロード|下載|下载|descargar|télécharger|herunterladen)$/i.test((t||'').trim())));
        const links=actions.filter(a=>a.href&&(a.hasAttribute('download')||a.closest('[class*=download i]'))).map(a=>[a.innerText.trim(),a.href]);
        return {playing:document.querySelector('video')?.currentSrc||'',key:location.pathname.split('/').slice(1,3).join('/'),title:document.querySelector('h1')?.innerText||'',allowed:allowed||links.length>0,links,blocked:"+confirmation+@"}
    })()";
    async Task<SavePage> PageForSave(){
        return json.Deserialize<SavePage>(await site.ExecuteScriptAsync(savePageScript));
    }
    async void LoadChoices(bool refresh=false){
        if(pendingSave||saving||closed)return;
        int seq=++lookup;
        string key=SourceKey();
        choicesKey="";choices=new Choice[0];
        Post(new {loadingQuality=true});
        string error=IlamaLanguage.T("画質を取得できませんでした。動画を再読み込みしてから再試行してください。");
        try{
            if(refresh&&key!=""){
                var oldAddress=site.Source.AbsoluteUri;
                MediaMeta previous;
                if(media.TryGetValue(key,out previous))variants.Remove(FileIdentity(previous.fileUrl));
                media.Remove(key);
                site.CoreWebView2.Reload();
                await Task.Delay(650);
                if(seq!=lookup||closed)return;
                if(site.Source.AbsoluteUri==oldAddress)Pause();
            }
            for(int attempt=0;attempt<(refresh?55:24)&&key!="";attempt++){
                if(seq!=lookup||closed)return;
                if(SourceKey()!=key){error=IlamaLanguage.T("動画が変更されました。再取得してください。");break;}
                var page=await PageForSave();
                if(seq!=lookup||closed)return;
                if(SourceKey()!=key){error=IlamaLanguage.T("動画が変更されました。再取得してください。");break;}
                if(page!=null&&page.key==key){
                    if(page.blocked){error=IlamaLanguage.T("サイトの確認画面を完了してから再試行してください。");break;}
                    if(page.allowed){
                        MediaMeta meta;Choice[] catalog=null;
                        if(media.TryGetValue(key,out meta))variants.TryGetValue(FileIdentity(meta.fileUrl),out catalog);
                        if(meta==null&&!String.IsNullOrEmpty(page.playing)){
                            catalog=variants.Values.LastOrDefault(set=>set.Any(x=>x.view==page.playing));
                        }
                        var direct=(page.links??new string[0][]).Where(a=>a!=null&&a.Length==2).Select(a=>MakeChoice(a[0],a[1],null));
                        var options=(catalog??new Choice[0]).Concat(direct).Where(c=>c!=null).GroupBy(c=>c.label).Select(g=>g.First())
                            .OrderByDescending(c=>c.label=="Source"?99999:Int32.Parse(c.label.TrimEnd('p'))).ToArray();
                        if(options.Length>0){
                            choices=options;choicesKey=key;fileTitle=meta==null?page.title:meta.title;
                            Post(new {qualities=choices.Select(c=>new {id=c.id,label=c.label,bytes=c.bytes}).ToArray(),videoTitle=fileTitle??""});
                            return;
                        }
                    }else error=IlamaLanguage.T("この作品で利用できるダウンロードを確認できません。");
                }
                await Task.Delay(350);
            }
        }catch{}
        if(!closed&&seq==lookup)Post(new {qualityError=error});
    }
    async Task SetupTransfer(CoreWebView2Environment env){
        ShowPart(transfer,true);
        await transfer.EnsureCoreWebView2Async(env);
        ShowPart(transfer,false);
        var w=transfer.CoreWebView2;
        w.IsMuted=true;w.Settings.IsScriptEnabled=false;w.Settings.IsWebMessageEnabled=false;
        w.NewWindowRequested+=(o,a)=>a.Handled=true;
        w.NavigationStarting+=(o,a)=>{if(!pendingSave||DownloadUrl(a.Uri)==null)a.Cancel=true;};
        w.DownloadStarting+=Download;
        w.NavigationCompleted+=async(o,a)=>{
            var job=pending;
            if(!pendingSave||a.WebErrorStatus==CoreWebView2WebErrorStatus.OperationCanceled)return;
            await Task.Delay(650);
            if(pendingSave&&pending==job)FailPending(IlamaLanguage.T("配信元が動画ファイルを返しませんでした。画質を再取得してください。"));
        };
    }
    void FailPending(string why){
        pendingSave=false;pendingTransferOwner=null;
        try{transfer.CoreWebView2.Stop();}catch{}
        Report(why,false);
    }
    static string SafeTitle(string value,string key){
        string name=Regex.Replace(value??"",@"[\\/:*?""<>|\x00-\x1F]","_").Trim().TrimEnd('.');
        return String.IsNullOrEmpty(name)?key.Substring(6):name;
    }
    async Task StartTransfer(Job j){
        string k=SourceKey();
        var choice=choices.FirstOrDefault(c=>c.id==j.quality);
        if(k==""||k!=choicesKey||choice==null){Report(IlamaLanguage.T("作品または画質が変わりました。画質を再取得してください。"),false);return;}
        if(j.mode=="clip"&&playerDuration>0&&j.end>playerDuration+1){Report(IlamaLanguage.T("終了時刻が動画の長さを超えています"),false);return;}
        var owner=site;
        pending=j;pendingSave=true;pendingKey=k;pendingTransferOwner=owner;
        Report(IlamaLanguage.T("選択した画質を確認中…"),true);
        SavePage page;
        try{page=await PageForSave();}
        catch{
            // An instant tab close can dispose this WebView during the
            // asynchronous check. Do not touch a newer pending/download job.
            if(pendingSave&&pending==j&&pendingTransferOwner==owner)
                FailPending(IlamaLanguage.T("この動画で利用できる画質を再取得してください。"));
            return;
        }
        if(!pendingSave||pending!=j||pendingTransferOwner!=owner)return;
        if(page==null||!page.allowed||page.blocked||page.key!=k||site!=owner||SourceKey()!=k){FailPending(IlamaLanguage.T("この動画で利用できる画質を再取得してください。"));return;}
        j.name=SafeTitle(fileTitle,k);
        j.label=choice.label;
        Report(IlamaLanguage.T("{0} の取得を開始しています…",choice.label),true);
        try{transfer.CoreWebView2.Navigate(choice.url);}
        catch{
            if(pendingSave&&pending==j&&pendingTransferOwner==owner)
                FailPending(IlamaLanguage.T("保存を開始できませんでした。画質を再取得してください。"));
            return;
        }
        await Task.Delay(30000);
        if(pendingSave&&pending==j)FailPending(IlamaLanguage.T("接続がタイムアウトしました。画質を再取得してお試しください。"));
    }
}