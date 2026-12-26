using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
using Microsoft.Web.WebView2.Core;
using Dict=System.Collections.Generic.Dictionary<string,object>;

partial class Luma {
    System.Windows.Controls.Button prevList,nextList;
    class PlaylistQueue {
        public string[] keys{get;set;}
        public int index{get;set;}
    }
    PlaylistQueue queue;
    void StartQueue(string raw){
        try{
            var q=json.Deserialize<PlaylistQueue>(raw);
            if(q==null||q.keys==null||q.index<0||q.index>=q.keys.Length||
                q.keys.Any(k=>!Regex.IsMatch(k??"",@"\Avideo/[\w-]{3,100}\z")))return;
            queue=q;StepQueue(0);
        }catch{queue=null;UpdateQueue("");}
    }
    void UpdateQueue(string key){
        int i=queue==null?-1:Array.IndexOf(queue.keys,key);
        ShowPart(prevList,i>=0);ShowPart(nextList,i>=0);
        if(i<0)return;
        queue.index=i;
        prevList.IsEnabled=i>0;nextList.IsEnabled=i+1<queue.keys.Length;
        nextList.Content=IlamaLanguage.T("{0} / {1}　次へ ▶",i+1,queue.keys.Length);
    }
    void StepQueue(int offset){
        if(queue==null)return;
        int i=queue.index+offset;
        if(i<0||i>=queue.keys.Length)return;
        string key=queue.keys[i];
        Navigate(root+key);UpdateQueue(key);
        Post(new {queueOpened=key});
    }
    class SocialQuery {
        public string kind{get;set;}
        public string author{get;set;}
        public string list{get;set;}
        public int page{get;set;}
        public int pages{get;set;}
        public string sort{get;set;}
        public string date{get;set;}
        public string tags{get;set;}
    }
    class SocialPage {
        public int? count{get;set;}
        public int? page{get;set;}
        public int? limit{get;set;}
        public Dict[] results{get;set;}
    }
    class SocialItem {
        public string id,key,title,author,handle,uid,thumb,at,excerpt,fileId;
        public int number,views,likes,rank;
        public string[] tags;
        public int height,duration;
        public string published;
        public bool liked;
    }
    TaskCompletionSource<SocialPage> socialReply;
    SocialQuery socialQuery;
    int socialPage;
    string previousRoute;
    int previousPage;
    static string Field(Dict d,string name){
        object v;return d!=null&&d.TryGetValue(name,out v)&&v!=null?v.ToString():"";
    }
    static Dict ObjectField(Dict d,string name){
        object v;return d!=null&&d.TryGetValue(name,out v)?v as Dict:null;
    }
    static bool GoodId(string id){return Regex.IsMatch(id??"",@"\A[a-zA-Z0-9_-]{1,100}\z");}
    static bool GoodHandle(string id){return Regex.IsMatch(id??"",@"\A[a-zA-Z0-9_-][a-zA-Z0-9_.-]{0,99}\z");}
    static string ChartRoute(SocialQuery q){
        if(!new[]{"trending","popularity","date","views","likes"}.Contains(q.sort)||
            !Regex.IsMatch(q.date??"",@"\A(?:20[0-9]{2}(?:-(?:[1-9]|1[012]))?)?\z")||
            (q.tags??"").Length>900||(q.tags??"").Split(',').Any(t=>t.Length>80||t.Any(Char.IsControl)))
            throw new InvalidDataException(IlamaLanguage.T("並び順・年月・タグを確認してください"));
        return "videos?sort="+q.sort+(String.IsNullOrEmpty(q.date)?"":"&date="+q.date)+
            (String.IsNullOrEmpty(q.tags)?"":"&tags="+Uri.EscapeDataString(q.tags));
    }
    static string Param(Uri u,string key){
        var m=Regex.Match(u.Query,@"[?&]"+key+"=([^&]*)");
        return m.Success?Uri.UnescapeDataString(m.Groups[1].Value.Replace("+"," ")):"";
    }
    static bool SocialEndpoint(Uri u,SocialQuery q,int page){
        if(u.Scheme!="https"||u.Host!="api.iwara.tv"||u.UserInfo!=""||!u.IsDefaultPort)return false;
        string path=u.AbsolutePath.TrimEnd('/');
        var m=Regex.Match(u.Query,@"[?&]page=(\d+)(?:&|$)");
        if(q.kind=="chart")return path=="/videos"&&(m.Success?m.Groups[1].Value==page.ToString():page==0)
            &&Param(u,"sort")==q.sort&&Param(u,"date")== (q.date??"")&&Param(u,"tags")== (q.tags??"")
            &&!Regex.IsMatch(u.Query,@"[?&](user|subscribed|playlist)(=|&|$)");
        if(!m.Success||m.Groups[1].Value!=page.ToString())return false;
        if(q.kind=="following")return Regex.IsMatch(path,@"^/user/[\w-]+/following$");
        if(q.kind=="playlists")return path=="/playlists"&&Regex.IsMatch(u.Query,@"[?&]user=");
        if(q.kind=="playlist")return path=="/playlist/"+q.list+"/videos"||path=="/playlist/"+q.list||path=="/videos"&&Regex.IsMatch(u.Query,@"[?&]playlist="+Regex.Escape(q.list)+"(?:&|$)");
        return path=="/"+q.kind&&Regex.IsMatch(u.Query,String.IsNullOrEmpty(q.author)?@"[?&]subscribed(?:=|&|$)":@"[?&]user=");
    }
    TaskCompletionSource<SocialPage> socialReplyReading;
    async void OnSocialResponse(object sender,CoreWebView2WebResourceResponseReceivedEventArgs e){
        var target=socialReply;
        if(target==null||target.Task.IsCompleted)return;
        try{
            if(e.Request.Method!="GET"||!SocialEndpoint(new Uri(e.Request.Uri),socialQuery,socialPage))return;
            int code=e.Response.StatusCode;
            if(code==401){
                await Task.Delay(2500);
                if(socialReply!=target||socialReplyReading==target||target.Task.IsCompleted||closed||cancel)return;
            }
            if(code!=200)throw new InvalidDataException(code==429?IlamaLanguage.T("アクセスが集中しています。時間を置いてください"):code==401?IlamaLanguage.T("公式サイトのログイン状態をご確認ください"):code==403?IlamaLanguage.T("閲覧できません（403）。公開範囲や接続を確認してください"):IlamaLanguage.T("一覧を取得できませんでした（{0}）",code));
            socialReplyReading=target;
            using(var stream=await e.Response.GetContentAsync())
            using(var reader=new StreamReader(stream)){
                var result=json.Deserialize<SocialPage>(await reader.ReadToEndAsync());
                if(target!=socialReply)return;
                if(result==null||result.results==null||!result.count.HasValue||result.count<0||result.page!=socialPage||
                    !result.limit.HasValue||result.limit<=0||result.results.Length>result.limit)
                    throw new InvalidDataException(IlamaLanguage.T("公式の件数とページ番号を確認できません"));
                target.TrySetResult(result);
            }
        }catch(System.Runtime.InteropServices.COMException){
            // The SPA cancels its first request during filter changes. Wait for the matching retry.
        }catch(Exception ex){target.TrySetException(ex is InvalidDataException?ex:new InvalidDataException(IlamaLanguage.T("公式の一覧を読み取れませんでした")));}
    }
    static string[] TagIds(object values){
        var list=values as System.Collections.IEnumerable;
        if(list==null||values is string)return new string[0];
        return list.Cast<object>().Select(t=>t as string??Field(t as Dict,"id")).Where(t=>!String.IsNullOrWhiteSpace(t)&&t.Length<=80).Distinct().Take(40).ToArray();
    }
    static int InfoNumber(Dict file,string key){
        int n;return Int32.TryParse(Field(file,key),out n)&&n>0?n:0;
    }
    static SocialItem Describe(Dict row,string kind){
        Dict work=kind=="playlist"?ObjectField(row,"video")??row:row;
        var user=ObjectField(work,"user");
        bool person=kind=="following";
        string id=Field(person?user:work,"id"),handle=Field(user,"username");
        if(!GoodId(id)||person&&!GoodHandle(handle))return null;
        string body=kind=="posts"?Field(work,"body"):"";
        int number;Int32.TryParse(Field(work,"numVideos"),out number);
        string name=Field(user,"name");
        object tagRows;
        var file=ObjectField(work,"file");
        return new SocialItem{views=InfoNumber(work,"numViews"),likes=InfoNumber(work,"numLikes"),liked=String.Equals(Field(work,"liked"),"true",StringComparison.OrdinalIgnoreCase),tags=work!=null&&work.TryGetValue("tags",out tagRows)?TagIds(tagRows):new string[0],
            fileId=Field(file,"id"),height=InfoNumber(file,"height"),duration=InfoNumber(file,"duration"),published=Field(work,"createdAt"),id=id,key=(kind=="playlist"?"video":kind.TrimEnd('s'))+"/"+id,title=Field(work,"title"),
            uid=Field(user,"id"),handle=GoodHandle(handle)?handle:"",author=name==""?handle:name,
            at=Field(work,"createdAt"),thumb="",number=number,excerpt=body.Substring(0,Math.Min(320,body.Length))};
    }
    async Task<string> OwnProfile(){
        feed.CoreWebView2.Navigate(root+"subscriptions/videos");
        for(int i=0;i<64;i++){
            await Task.Delay(350);
            if(cancel||closed)throw new OperationCanceledException();
            string handle=json.Deserialize<string>(await feed.ExecuteScriptAsync(@"(()=>{if(!location.pathname.startsWith('/subscriptions'))return '';return document.querySelector('.userDropdownContent a[href$=""/playlists""]')?.pathname.split('/')[2]||''})()"));
            if(GoodHandle(handle))return handle;
        }
        throw new InvalidDataException(IlamaLanguage.T("プロフィールを取得できません。接続と公式サイトの表示を確認してください"));
    }
    async Task<bool> ClickPage(int page){
        return await feed.ExecuteScriptAsync(@"(()=>{let n=[...document.querySelectorAll('.pagination__item')].find(x=>x.innerText.trim()==='"+(page+1)+@"'&&!x.classList.contains('pagination__item--disabled'));if(!n)return false;n.click();return true})()")=="true";
    }
    async Task<SocialPage> SocialFetch(SocialQuery q,string route,int page,bool advance){
        await YieldToVideo();
        socialQuery=q;socialPage=page;
        var signal=socialReply=new TaskCompletionSource<SocialPage>(TaskCreationOptions.RunContinuationsAsynchronously);
        try{
            bool sequential=page>0&&previousRoute==route&&previousPage+1==page&&new Uri(feed.CoreWebView2.Source).AbsolutePath=="/"+route;
            previousRoute=null;
            if(!(advance||sequential)||!await ClickPage(page)){
                string url=root+route+(route.Contains("?")?"&":"?")+"page="+page;
                if(feed.CoreWebView2.Source==url)feed.CoreWebView2.Reload();
                else feed.CoreWebView2.Navigate(url);
            }
            for(int i=0;i<145&&!signal.Task.IsCompleted;i++){
                if(cancel||closed)throw new OperationCanceledException();
                await Task.Delay(240);
                if(i==18&&page>0&&q.kind!="chart"&&!signal.Task.IsCompleted)await ClickPage(page);
            }
            if(!signal.Task.IsCompleted)throw new InvalidDataException(IlamaLanguage.T("一覧の応答がタイムアウトしました。時間を置いて再試行してください"));
            var reply=await signal.Task;previousRoute=route;previousPage=page;return reply;
        }finally{socialReply=null;socialReplyReading=null;}
    }
    async Task AddPictures(List<SocialItem> items,string kind){
        if(items.Count==0||kind=="posts")return;
        for(int i=0;i<6;i++){
            await Task.Delay(220);
            if(cancel||closed)throw new OperationCanceledException();
            if(kind=="following"){
                string raw=await feed.ExecuteScriptAsync(@"(()=>{let data={};for(const a of document.querySelectorAll('a[href*=""/profile/""]')){
                  const img=a.querySelector('img'),user=a.pathname.split('/')[2];
                  if(img&&user&&img.src.includes('/image/avatar/'))data[user]=img.src
                }return data})()");
                var map=json.Deserialize<Dictionary<string,string>>(raw);
                if(map==null||map.Count==0&&i<2)continue;
                foreach(var x in items){string url;if(map.TryGetValue(x.handle,out url))x.thumb=url;}
                return;
            }
            if(kind=="playlists")return;
            var snapshot=json.Deserialize<Snapshot>(await feed.ExecuteScriptAsync(script));
            if(snapshot==null)continue;
            var cards=snapshot.rows.ToDictionary(x=>Field(x,"key"));
            foreach(var x in items){Dict card;if(cards.TryGetValue(x.key,out card))x.thumb=Field(card,"thumb");}
            if(items.All(x=>cards.ContainsKey(x.key)))return;
        }
    }
    async void SyncSocial(string raw){
        if(running){Post(new {social="error",message=IlamaLanguage.T("更新が終わってからもう一度お試しください")});return;}
        running=true;cancel=false;
        try{
            var q=json.Deserialize<SocialQuery>(raw);
            if(q==null||!new[]{"following","playlists","videos","images","posts","playlist","chart"}.Contains(q.kind)||
               q.pages<0||q.pages>1000||q.page<0||q.page>100000||!String.IsNullOrEmpty(q.author)&&!GoodHandle(q.author)||q.kind=="playlist"&&!GoodId(q.list))throw new InvalidDataException(IlamaLanguage.T("一覧を選択してください"));
            bool full=q.kind=="following"||q.kind=="playlists"||q.kind=="playlist";
            Post(new {social="progress",message=full?IlamaLanguage.T("プロフィールと一覧を確認中…"):IlamaLanguage.T("新着を読み込み中…")});
            string route;
            bool chart=q.kind=="chart";
            if(chart)route=ChartRoute(q);
            else if(q.kind=="playlist")route="playlist/"+q.list;
            else if(full)route="profile/"+await OwnProfile()+"/"+q.kind;
            else route=(String.IsNullOrEmpty(q.author)?"subscriptions":"profile/"+q.author)+"/"+q.kind;
            var ids=new HashSet<string>();
            var all=new List<SocialItem>();
            int count=-1,limit=0;
            // Only profile and playlist responses carry a stable total. Video counts
            // can mean just "one more result after this page".
            int span=q.pages==0&&!full?1:q.pages;
            for(int n=q.page;;n++){
                if(cancel||closed)throw new OperationCanceledException();
                var data=await SocialFetch(q,route,n,n>q.page&&!chart);
                if(count<0){count=data.count.Value;limit=data.limit.Value;}
                if(limit!=data.limit||full&&(count!=data.count||data.results.Length!=Math.Min(limit,Math.Max(0,count-n*limit))))
                    throw new InvalidDataException(IlamaLanguage.T("一覧の件数が変わりました。再更新してください"));
                var items=data.results.Select((r,i)=>{
                    var item=Describe(r,chart?"videos":q.kind);
                    if(item!=null&&chart)item.rank=n*limit+i+1;
                    return item;
                }).Where(x=>x!=null&&ids.Add(x.id)).ToList();
                if(items.Count!=data.results.Length&&(!chart||items.Count==0))
                    throw new InvalidDataException(IlamaLanguage.T("ページに重複または不明な項目があります。再度更新してください"));
                await AddPictures(items,q.kind);
                // Transfer bounded blocks so long ranges do not exceed WebView message limits.
                if(all.Count+items.Count>512){
                    Post(new {social="chunk",query=q,items=all});
                    all.Clear();
                }
                all.AddRange(items);
                if(cancel||closed)throw new OperationCanceledException();
                bool more=(long)(n+1)*limit<data.count.Value;
                if(more&&data.results.Length!=limit)throw new InvalidDataException(IlamaLanguage.T("ページに欠落があります。再更新してください"));
                if(!more||span>0&&n-q.page+1>=span){
                    if(full&&q.page==0&&!more&&count!=ids.Count)throw new InvalidDataException(IlamaLanguage.T("公式 {0} 件のうち {1} 件を確認。前回の一覧を保持しました",count,ids.Count));
                    Post(new {social="data",query=q,items=all,more=more,endPage=n,pageSize=limit,total=full?count:-1,official=root+route});
                    return;
                }
                if(chart&&n==0)Post(new {social="preview",query=q,items=items,pageSize=limit});
                Post(new {social="progress",message=IlamaLanguage.T("{0} 件取得　{1} ページ目を読み込み中…",ids.Count,n+2)});
                await Task.Delay(600);
            }
        }catch(Exception ex){
            if(!closed)Post(new {social="error",message=cancel?IlamaLanguage.T("更新を停止しました"):ex is InvalidDataException?ex.Message:IlamaLanguage.T("更新できませんでした。再試行してください")});
        }finally{running=false;}
    }
}
