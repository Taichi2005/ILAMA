using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

partial class Luma {
    // Separate from the player and social sync so neither can steal a page.
    readonly WebView2CompositionControl searchView=new WebView2CompositionControl();
    Task searchReady;
    TaskCompletionSource<SocialPage> searchResponse;
    class SearchPageRequest {
        public int id{get;set;}
        public string word{get;set;}
        public int page{get;set;}
    }
    SearchPageRequest searchPage;
    async Task InitOfficialSearch(){
        ShowPart(searchView,true);
        try{
            var env=home.CoreWebView2.Environment;
            await searchView.EnsureCoreWebView2Async(env);
            var w=searchView.CoreWebView2;
            w.IsMuted=true;
            w.Settings.IsWebMessageEnabled=false;
            w.NavigationStarting+=(s,e)=>{if(!Safe(e.Uri))e.Cancel=true;};
            w.NewWindowRequested+=(s,e)=>e.Handled=true;
            await InstallShield(w,env);
            w.WebResourceResponseReceived+=SearchReceived;
        }finally{ShowPart(searchView,false);}
    }
    async void SearchReceived(object sender,CoreWebView2WebResourceResponseReceivedEventArgs e){
        var q=searchPage;
        var signal=searchResponse;
        if(q==null||signal==null||signal.Task.IsCompleted||e.Request.Method!="GET")return;
        try{
            var url=new Uri(e.Request.Uri);
            if(url.Scheme!="https"||url.Host!="api.iwara.tv"||!url.IsDefaultPort||url.UserInfo!="")return;
            if(q.word.Length>0){
                if(url.AbsolutePath!="/search"||Param(url,"type")!="videos"||Param(url,"query")!=q.word)return;
            }else if(!SocialEndpoint(url,new SocialQuery{kind="chart",sort="date"},q.page))return;
            string page=Param(url,"page");
            if(page!=q.page.ToString()&&!(q.page==0&&page==""))return;
            int code=e.Response.StatusCode;
            if(code!=200)throw new InvalidDataException("HTTP "+code);
            using(var stream=await e.Response.GetContentAsync())
            using(var reader=new StreamReader(stream)){
                var result=json.Deserialize<SocialPage>(await reader.ReadToEndAsync());
                if(result==null||result.page!=q.page||!result.limit.HasValue||result.limit<=0||
                   result.results==null||!result.count.HasValue||result.count<0||result.results.Length>result.limit)
                    throw new InvalidDataException(IlamaLanguage.T("公式のページ情報が不正です"));
                signal.TrySetResult(result);
            }
        }catch(System.Runtime.InteropServices.COMException){ /* A cancelled SPA request may be replaced. */ }
        catch(Exception ex){signal.TrySetException(ex);}
    }
    void StopOfficialSearch(){
        if(searchResponse==null)return;
        searchResponse.TrySetCanceled();
        searchResponse=null;searchPage=null;
        if(searchView.CoreWebView2!=null)searchView.Stop();
    }
    async void ReadOfficialSearch(string raw){
        var q=json.Deserialize<SearchPageRequest>(raw);
        if(q==null||q.id<=0)return;
        if(q.word==null||q.word.Length>120||q.word.Any(Char.IsControl)||q.page<0||searchResponse!=null){
            Post(new {catalogReply=q.id,searchError=IlamaLanguage.T("公式検索を開始できません")});return;
        }
        var signal=new TaskCompletionSource<SocialPage>(TaskCreationOptions.RunContinuationsAsynchronously);
        searchResponse=signal;
        try{
            if(searchReady==null||searchReady.IsFaulted)searchReady=InitOfficialSearch();
            await searchReady;
            if(searchResponse!=signal||closed)return;
            var w=searchView.CoreWebView2;
            var route=q.word==""?"videos?sort=date":"search?type=videos&query="+Uri.EscapeDataString(q.word);
            string address=root+route+"&page="+q.page;
            searchPage=q;
            if(w.Source==address)w.Reload();else w.Navigate(address);
            if(await Task.WhenAny(signal.Task,Task.Delay(32000))!=signal.Task)
                throw new InvalidDataException(IlamaLanguage.T("公式の応答待ちが時間切れです"));
            var page=await signal.Task;
            var items=page.results.Select(row=>Describe(row,"videos")).ToArray();
            if(items.Any(x=>x==null))throw new InvalidDataException(IlamaLanguage.T("作品IDを確認できません"));
            int matched=0;
            for(int n=0;n<9&&items.Length>0;n++){
                await Task.Delay(180);
                if(searchResponse!=signal||closed)return;
                var snapshot=json.Deserialize<Snapshot>(await searchView.ExecuteScriptAsync(script));
                if(snapshot==null||snapshot.rows==null)continue;
                var cards=snapshot.rows.ToDictionary(x=>Field(x,"key"));
                matched=0;
                foreach(var item in items){
                    Dictionary<string,object> card;
                    if(!cards.TryGetValue(item.key,out card))continue;
                    matched++;
                    item.thumb=Field(card,"thumb");
                }
                if(matched==items.Length)break;
            }
            if(searchResponse==signal&&!closed)
                Post(new {catalogReply=q.id,official=new {page=page.page,total=page.count,limit=page.limit,items,matched}});
        }catch(Exception ex){
            if(!closed&&searchResponse==signal)
                Post(new {catalogReply=q.id,searchError=ex is InvalidDataException?ex.Message:IlamaLanguage.T("公式画面の読み込みに失敗しました")});
        }finally{
            if(searchResponse==signal){searchPage=null;searchResponse=null;}
        }
    }
}
