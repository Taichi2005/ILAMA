using System;
using System.Linq;
using System.IO;
using System.Collections;
using System.Text.RegularExpressions;
using Microsoft.Web.WebView2.Core;
using Dict=System.Collections.Generic.Dictionary<string,object>;

partial class Luma {
    // Read only the response already received by a normal post tab. Never issue a request here.
    async void ReadViewedPost(object sender,CoreWebView2WebResourceResponseReceivedEventArgs e){
        try{
            if(closed||e.Request.Method!="GET"||e.Response.StatusCode!=200)return;
            Uri u;
            if(!Uri.TryCreate(e.Request.Uri,UriKind.Absolute,out u)||!SecureOrigin(u))return;
            bool club=u.Host=="fantia.jp"&&Regex.IsMatch(u.AbsolutePath,@"^/api/v1/posts/\d+$")&&u.Query=="";
            if(!club&&(u.Host!="api.fanbox.cc"||u.AbsolutePath!="/post.info"))return;
            string id=club?u.Segments.Last():Param(u,"postId");
            if(!Regex.IsMatch(id,@"^\d{1,16}$"))return;
            var w=sender as CoreWebView2;
            Uri page;
            if(w==null||!Uri.TryCreate(w.Source,UriKind.Absolute,out page)||!SecureOrigin(page)||
               page.AbsolutePath.TrimEnd('/')!="/posts/"+id||
               (club?page.Host!="fantia.jp":!page.Host.EndsWith(".fanbox.cc")))return;
            using(var body=await e.Response.GetContentAsync()){
                if(body==null||body.CanSeek&&body.Length>4000000)return;
                string raw;
                using(var reader=new StreamReader(body))raw=await reader.ReadToEndAsync();
                if(closed||raw.Length>4000000)return;
                var root=json.Deserialize<Dict>(raw);
                var p=ObjectField(club?root:ObjectField(root,"body"),"post");
                if(p==null||Field(p,"id")!=id)return;
                var authorId=club?Field(ObjectField(p,"fanclub"),"id"):Field(p,"creatorId").ToLowerInvariant();
                if(authorId==""||!club&&page.Host!=authorId+".fanbox.cc")return;
                object evidence;
                if(club){
                    object contents;
                    if(!p.TryGetValue("post_contents",out contents)||!(contents is IList)||Field(p,"is_fanclub_joined")!="True")return;
                    evidence=new {post_contents=((IList)contents).OfType<Dict>().Select(c=>{
                        Uri embed;
                        string url=Uri.TryCreate(Field(c,"embed_url"),UriKind.Absolute,out embed)&&embed.Scheme=="https"?"https://"+embed.Host+"/":"";
                        var ext=Field(c,"filename").Split('.').Last();
                        return new {embed_url=url,hls_uri=Field(c,"hls_uri")!="",visible_status=Field(c,"visible_status"),
                            content_type=Field(c,"content_type"),filename=Regex.IsMatch(ext,"^[a-zA-Z0-9]{2,5}$")?"."+ext:""};
                    }).ToArray()};
                }else{
                    var b=ObjectField(p,"body");
                    if(b==null||Field(p,"isRestricted")=="True")return;
                    object files;
                    var list=b.TryGetValue("files",out files)&&files is IList?((IList)files).OfType<Dict>():Enumerable.Empty<Dict>();
                    var all=list.Concat((ObjectField(b,"fileMap")??new Dict()).Values.OfType<Dict>());
                    var embeds=(ObjectField(b,"embedMap")??new Dict()).Values.OfType<Dict>().Concat(new[]{ObjectField(b,"video")});
                    evidence=new {body=new {files=all.Select(f=>new {extension=Field(f,"extension")}).ToArray(),
                        embedMap=embeds.Select(v=>new {provider=Field(v,"provider"),serviceProvider=Field(v,"serviceProvider")}).ToArray()}};
                }
                object source;
                var tags=club&&p.TryGetValue("tags",out source)&&source is IList?
                    ((IList)source).OfType<Dict>().Select(t=>Field(t,"name")).Where(t=>t.Length>0&&t.Length<=100).Take(32).ToArray():null;
                Post(new {circleObserved=club?"fantia":"fanbox",id,authorId,evidence,tags});
            }
        }catch(Exception ex){
            System.Diagnostics.Debug.WriteLine(ex.GetType().Name);
        }
    }
}
