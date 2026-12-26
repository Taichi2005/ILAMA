using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
using Microsoft.Web.WebView2.Core;

partial class Luma {
    class FavoritePage {
        public int? count{get;set;}
        public int? limit{get;set;}
        public int? page{get;set;}
        public Favorite[] results{get;set;}
    }
    class Favorite {
        public Work video{get;set;}
        public Work image{get;set;}
    }
    class Work {
        public string id{get;set;}
        public string title{get;set;}
        public object[] tags{get;set;}
        public Dictionary<string,object> file{get;set;}
        public Dictionary<string,object> user{get;set;}
        public string createdAt{get;set;}
    }
    static void FillDetails(Dictionary<string,object> card,Work x){
        var tags=TagIds(x.tags);
        if(tags.Length>0)card["tags"]=tags;
        card["uid"]=Field(x.user,"id");card["handle"]=Field(x.user,"username");
        if(Field(card,"author")=="")card["author"]=Field(x.user,"name");
        card["fileId"]=Field(x.file,"id");
        card["duration"]=InfoNumber(x.file,"duration");card["height"]=InfoNumber(x.file,"height");
        card["published"]=x.createdAt;
    }
    class FavoriteReport {
        public string type;
        public int total=-1,pages,duplicates,unavailable,missingCards;
        public bool finished;
        public string error="";
        public int httpStatus;
        public readonly HashSet<string> ids=new HashSet<string>();
        public string Summary(){
            return IlamaLanguage.T("{0} {1} / {2} 件",type,ids.Count,total<0?IlamaLanguage.T("未確認"):total.ToString())+
                (duplicates>0?IlamaLanguage.T("（重複 {0}）",duplicates):"")+(unavailable>0?IlamaLanguage.T("（ID 不明 {0}）",unavailable):"")+
                (error!=""?"　"+error:"");
        }
    }
    sealed class FavoriteHttpException : Exception {
        public readonly int StatusCode;
        public FavoriteHttpException(int statusCode,string message):base(message){StatusCode=statusCode;}
    }
    string expectedPath,commitId;
    int expectedPage;
    TaskCompletionSource<FavoritePage> response;
    TaskCompletionSource<bool> committed;
    TaskCompletionSource<FavoritePage> responseReading;
    async void FavoriteResponse(object sender,CoreWebView2WebResourceResponseReceivedEventArgs args){
        var target=response;
        if(target==null||target.Task.IsCompleted)return;
        try{
            var uri=new Uri(args.Request.Uri);
            if(uri.Scheme!="https"||uri.Host!="api.iwara.tv"||uri.AbsolutePath.TrimEnd('/')!=expectedPath||args.Request.Method!="GET")return;
            var m=Regex.Match(uri.Query,@"[?&]page=(\d+)(?:&|$)");
            if((m.Success?Int32.Parse(m.Groups[1].Value):0)!=expectedPage)return;
            int statusCode=args.Response.StatusCode;
            if(statusCode==401){
                // The site can complete a follow-up request itself. Never replay the request here.
                await Task.Delay(2500);
                if(response!=target||responseReading==target||target.Task.IsCompleted||closed||cancel)return;
            }
            if(statusCode!=200){
                target.TrySetException(new FavoriteHttpException(statusCode,statusCode==401?IlamaLanguage.T("ログイン状態を確認してください"):statusCode==403?IlamaLanguage.T("閲覧できません（403）。公開範囲や接続を確認してください"):statusCode==429?IlamaLanguage.T("アクセス集中。時間を置いてください"):IlamaLanguage.T("公式の応答エラー {0}",statusCode)));return;
            }
            responseReading=target;
            using(var stream=await args.Response.GetContentAsync())
            using(var reader=new StreamReader(stream)){
                var result=json.Deserialize<FavoritePage>(await reader.ReadToEndAsync());
                if(target!=response)return;
                if(result==null||result.page!=expectedPage||!result.count.HasValue||result.count<0||
                   !result.limit.HasValue||result.limit<=0||result.results==null||result.results.Length>result.limit)
                    throw new InvalidDataException(IlamaLanguage.T("ページ番号または件数が一致しません"));
                target.TrySetResult(result);
            }
        }catch(Exception ex){target.TrySetException(ex is InvalidDataException||ex is FavoriteHttpException?ex:new InvalidDataException(IlamaLanguage.T("一覧の形式を確認できません")));}
    }
    async Task<FavoritePage> FetchPage(string route,int page){
        await YieldToVideo();
        expectedPath="/"+route;expectedPage=page;
        var task=response=new TaskCompletionSource<FavoritePage>(TaskCreationOptions.RunContinuationsAsynchronously);
        try{
            string url=root+route+"?page="+page;
            if(feed.CoreWebView2.Source==url)feed.CoreWebView2.Reload();
            else feed.CoreWebView2.Navigate(url);
            const int attempts=160;
            for(int i=0;i<attempts&&!task.Task.IsCompleted;i++){
                if(cancel||closed)throw new OperationCanceledException();
                await Task.Delay(250);
            }
            if(!task.Task.IsCompleted)throw new TimeoutException();
            return await task.Task;
        }finally{response=null;responseReading=null;}
    }
    async Task SaveFavorites(object[] entries,long order,string[] verify){
        var pending=committed=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        commitId=Guid.NewGuid().ToString("N");
        try{
            Post(new {kind="like",bulk=true,baseTime=order,rows=entries,receipt=commitId,verify=verify});
            await Task.WhenAny(pending.Task,Task.Delay(15000));
            if(!pending.Task.IsCompleted||!pending.Task.Result)throw new InvalidDataException(IlamaLanguage.T("保存結果を確認できません"));
        }finally{commitId=null;committed=null;}
    }
    async Task ReadFavorites(string type,bool firstOnly,FavoriteReport report,int pages=0){
        string route="favorites/"+type+"s";
        int limit=0;
        long order=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        try{
            for(int page=0;!cancel&&!closed;page++){
                string label=IlamaLanguage.T("{0}　{1} ページ",report.type,(page+1)+(limit>0?" / "+((report.total-1)/limit+1):""));
                Post(new {sync=true,progress=IlamaLanguage.T("{0}を確認中　保存確認済み {1} 件",label,report.ids.Count)});
                FavoritePage data=null;
                for(int attempt=0;attempt<2;attempt++){
                    try{data=await FetchPage(route,page);break;}
                    catch(TimeoutException){
                        if(attempt!=0)throw;
                        Post(new {sync=true,progress=IlamaLanguage.T("{0}を再試行中…",label)});
                        feed.Stop();
                    }
                    await Task.Delay(1000);
                    if(cancel||closed)return;
                }
                if(cancel||closed)return;
                if(page==0){report.total=data.count.Value;limit=data.limit.Value;}
                if(data.count!=report.total||data.limit!=limit)throw new InvalidDataException(IlamaLanguage.T("更新中に公式件数が変わりました。再更新してください"));
                int expected=Math.Min(limit,report.total-page*limit);
                if(data.results.Length!=expected)throw new InvalidDataException(IlamaLanguage.T("公式のページ件数が一致しません"));
                var ids=new HashSet<string>();
                var works=new List<Work>();
                foreach(var entry in data.results){
                    var x=entry==null?null:(type=="video"?entry.video:entry.image);
                    if(x==null||!Regex.IsMatch(x.id??"",@"\A[a-zA-Z0-9_-]{3,100}\z")){report.unavailable++;continue;}
                    string key=type+"/"+x.id;
                    if(report.ids.Contains(key)||!ids.Add(key)){report.duplicates++;continue;}
                    works.Add(x);
                }
                var cards=new Dictionary<string,Dictionary<string,object>>();
                for(int tick=0;ids.Count>0&&tick<8;tick++){
                    if(cancel||closed)return;
                    await Task.Delay(230);
                    var snap=json.Deserialize<Snapshot>(await feed.ExecuteScriptAsync(script));
                    if(snap==null||!Safe(snap.url)||new Uri(snap.url).AbsolutePath.TrimEnd('/')!="/"+route)continue;
                    foreach(var row in snap.rows){
                        string key=row["key"].ToString();
                        if(ids.Contains(key))cards[key]=row;
                    }
                    if(cards.Count==ids.Count)break;
                }
                if(cancel||closed)return;
                var entries=works.Select(x=>{
                    string key=type+"/"+x.id;
                    Dictionary<string,object> card;
                    if(!cards.TryGetValue(key,out card)){
                        report.missingCards++;
                        card=new Dictionary<string,object>{{"key",key},{"title",x.title??""}};
                    }
                    FillDetails(card,x);
                    return (object)card;
                }).ToArray();
                if(entries.Length>0)await SaveFavorites(entries,order-page*(long)limit,ids.ToArray());
                report.ids.UnionWith(ids);report.pages++;
                if((long)(page+1)*limit>=report.total||firstOnly||pages>0&&page+1>=pages){
                    report.finished=report.ids.Count==report.total;
                    return;
                }
                if(!cancel&&!closed)await Task.Delay(750);
            }
        }catch(TimeoutException){report.error=IlamaLanguage.T("応答待ちが終了しました");}
        catch(OperationCanceledException){}
        catch(FavoriteHttpException ex){report.httpStatus=ex.StatusCode;report.error=ex.Message;}
        catch(InvalidDataException ex){report.error=ex.Message;}
        catch{report.error=IlamaLanguage.T("一覧の取得に失敗しました");}
    }
    async void SyncFavorites(string scope,bool firstOnly=false,int videoPages=0,int imagePages=0){
        if(running){Post(new {note=IlamaLanguage.T("現在の更新をお待ちください")});return;}
        running=true;cancel=false;
        var reports=new List<FavoriteReport>();
        try{
            foreach(var type in new[]{"video","image"}){
                if(cancel||closed)break;
                if(scope!="both"&&type!=scope)continue;
                var r=new FavoriteReport{type=type=="video"?IlamaLanguage.T("動画"):IlamaLanguage.T("画像")};
                reports.Add(r);
                await ReadFavorites(type,firstOnly,r,type=="video"?videoPages:imagePages);
                if(r.httpStatus==429||r.httpStatus==401||r.httpStatus==403)break;
            }
        }finally{
            running=false;
            if(!closed){
                bool complete=!cancel&&reports.Count==(scope=="both"?2:1)&&reports.All(r=>r.finished);
                string title=cancel?IlamaLanguage.T("停止"):firstOnly?IlamaLanguage.T("先頭のみ"):complete?IlamaLanguage.T("照合完了"):(videoPages+imagePages>0&&reports.All(x=>x.error==""))?IlamaLanguage.T("指定範囲"):IlamaLanguage.T("未完了");
                string summary=title+"　"+String.Join("　",reports.Select(r=>r.Summary()));
                Post(new {sync=false,progress=summary,destination="like",audit=scope=="both"&&videoPages+imagePages==0,verified=complete});
            }
        }
    }
}
