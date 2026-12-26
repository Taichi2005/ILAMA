using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Web.WebView2.Core;

partial class Luma {
    class Settings {public bool tray{get;set;} public bool noUpdates{get;set;} public bool allowAds{get;set;} public int size{get;set;} public string proxy{get;set;} public bool windowed{get;set;} public bool sharp{get;set;} }
    Settings active=new Settings{size=2000,proxy=""}, desired;
    string thumbDir, positionDir;
    long hits=0,stored=0,received=0,eligible=0,failed=0;
    string policy="";
    bool Valid(Settings x){
        if(x==null||!(new[]{0,512,1024,1536,2000}).Contains(x.size)||x.proxy==null)return false;
        var lines=x.proxy.Split(new[]{'\n','\r'},StringSplitOptions.RemoveEmptyEntries).Select(p=>p.Trim()).Where(p=>p.Length>0).ToArray();
        if(lines.Length>20||lines.Distinct(StringComparer.OrdinalIgnoreCase).Count()!=lines.Length)return false;
        foreach(var p in lines){
            Uri u;
            if(p.Length>280||!Regex.IsMatch(p,@"\A(?:http|https|socks5)://[a-z0-9.-]+:[1-9]\d{0,4}\z",RegexOptions.IgnoreCase)
                ||!Uri.TryCreate(p,UriKind.Absolute,out u)||u.Port<=0||u.Port>65535||u.HostNameType==UriHostNameType.Unknown)return false;
        }
        x.proxy=String.Join("\n",lines);return true;
    }
    CoreWebView2EnvironmentOptions Options(){
        string f=Path.Combine(folder,"options.json");
        if(File.Exists(f)){
            try{var cfg=json.Deserialize<Settings>(File.ReadAllText(f));if(Valid(cfg))active=cfg;}catch{}
        }
        desired=active;
        // 12.4 and 12.5 can still own the shared environment with its old default.
        // Keep the current browser flags until the user closes those releases.
        if(!IlamaLanguage.Isolated&&!File.Exists(f)&&OlderDesktopRunning())active=new Settings{size=1536,proxy=""};
        return BrowserOptions();
    }
    static bool OlderDesktopRunning(){
        int id=System.Diagnostics.Process.GetCurrentProcess().Id;
        foreach(var p in System.Diagnostics.Process.GetProcessesByName("ILAMA")){
            using(p)try{
                if(p.Id!=id&&p.MainModule.FileVersionInfo.ProductName=="ILAMA"&&
                    new Version(p.MainModule.FileVersionInfo.FileVersion)<new Version(12,6))return true;
            }catch{}
        }
        return false;
    }
    CoreWebView2EnvironmentOptions BrowserOptions(){
        string flags=active.size>0?"--disk-cache-size="+(active.size*1048576L):"";
        if(active.proxy!="")flags+=" --proxy-server="+active.proxy.Replace('\n',',');
        return new CoreWebView2EnvironmentOptions(flags.Trim());
    }
    void Configure(string raw){
        var opt=json.Deserialize<Settings>(raw);
        if(!Valid(opt)){Post(new {note=IlamaLanguage.T("重複なしで最大20件です。1行に1件、方式・ホスト・ポートを確認してください。")});return;}
        string path=Path.Combine(folder,"options.json"),staging=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            File.WriteAllText(staging,json.Serialize(opt));
            if(File.Exists(path))File.Replace(staging,path,null);else File.Move(staging,path);
            desired=opt;
        }catch{Post(new {note=IlamaLanguage.T("設定を保存できませんでした。空き容量をご確認ください")});return;}
        finally{try{if(File.Exists(staging))File.Delete(staging);}catch{}}
        Post(new {saved=true});
    }
    async void Info(){
        try{
            long[] sizes=await Task.Run(()=>new[]{SizeOf(Path.Combine(folder,"browser","EBWebView","Default","Cache")),SizeOf(thumbDir)});
            Post(new {info=true,ruleState=ruleState,ruleBusy=updating,blocked=blocked,active=active,desired=desired,browser=sizes[0],thumb=sizes[1],hits=hits,stored=stored,received=received,eligible=eligible,failed=failed,policy=policy});
        }catch{}
    }
    static long SizeOf(string path){
        try{return new DirectoryInfo(path).EnumerateFiles("*",SearchOption.AllDirectories).Sum(x=>x.Length);}catch{return -1;}
    }
    static string Hash(string text){
        using(var hash=SHA256.Create())return BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(text))).Replace("-","");
    }
    // Only unsigned, cacheable public thumbnails. Never intercept media or API traffic.
    string Thumb(string url){
        Uri u;
        if(!Uri.TryCreate(url,UriKind.Absolute,out u)||u.Scheme!="https"||!u.Host.EndsWith(".iwara.tv")||u.Query!=""||u.UserInfo!=""||
            !Regex.IsMatch(u.AbsolutePath,@"^/(?:image|thumbnail)/",RegexOptions.IgnoreCase))return null;
        return Path.Combine(thumbDir,Hash(url)+".bin");
    }
    const long CoverBudget=2048L*1048576;
    int pruning;
    void Prune(){
        if(System.Threading.Interlocked.Exchange(ref pruning,1)!=0)return;
        try{
            long total=0;
            var now=DateTime.UtcNow;
            foreach(var f in new DirectoryInfo(thumbDir).GetFiles("*.bin").OrderByDescending(x=>x.LastAccessTimeUtc)){
                try{
                    if(f.LastWriteTimeUtc<=now||total+f.Length>CoverBudget)f.Delete();
                    else total+=f.Length;
                }catch(IOException){}
            }
        }catch{}finally{System.Threading.Interlocked.Exchange(ref pruning,0);}
    }
    static Tuple<string,byte[]> ReadCover(string file){
        if(File.GetLastWriteTimeUtc(file)<=DateTime.UtcNow)return null;
        // Keep expiry (LastWriteTime) independent of recency, even on NTFS volumes
        // with automatic access timestamps disabled.
        try{if(File.GetLastAccessTimeUtc(file)<DateTime.UtcNow.AddHours(-1))File.SetLastAccessTimeUtc(file,DateTime.UtcNow);}catch{}
        using(var reader=new BinaryReader(File.OpenRead(file))){
            string type=reader.ReadString();
            if(!Regex.IsMatch(type,"^image/(jpeg|png|webp|avif|gif)$"))return null;
            long size=reader.BaseStream.Length-reader.BaseStream.Position;
            if(size<=0||size>2500000)return null;
            var data=reader.ReadBytes((int)size);
            return data.Length==size?Tuple.Create(type,data):null;
        }
    }
    static void StoreCover(string file,string type,MemoryStream bytes,int seconds){
        string staging=file+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            using(var writer=new BinaryWriter(File.Create(staging))){
                writer.Write(type);
                writer.Write(bytes.GetBuffer(),0,(int)bytes.Length);
            }
            File.SetLastWriteTimeUtc(staging,DateTime.UtcNow.AddSeconds(Math.Min(seconds,7776000)));
            if(File.Exists(file))File.Replace(staging,file,null);
            else File.Move(staging,file);
        }finally{if(File.Exists(staging))File.Delete(staging);}
    }
    void SetCache(CoreWebView2Environment env){
        thumbDir=Directory.CreateDirectory(Path.Combine(folder,"covers")).FullName;
        positionDir=Directory.CreateDirectory(Path.Combine(folder,"positions")).FullName;
        Task.Run((Action)Prune);
        var h=home.CoreWebView2;
        h.AddWebResourceRequestedFilter("https://*.iwara.tv/*",CoreWebView2WebResourceContext.Image);
        h.WebResourceRequested+=async(s,e)=>{
            try{
                string file=Thumb(e.Request.Uri);
                if(file==null||e.Request.Method!="GET")return;
                using(var wait=e.GetDeferral()){
                    var item=await Task.Run(()=>ReadCover(file));
                    if(closed||item==null)return;
                    e.Response=env.CreateWebResourceResponse(new MemoryStream(item.Item2),200,"OK",
                        "Content-Type: "+item.Item1+"\r\nCache-Control: no-store\r\nX-Content-Type-Options: nosniff");
                    hits++;
                }
            }catch{failed++;}
        };
        h.WebResourceResponseReceived+=CaptureCover;
        feed.CoreWebView2.WebResourceResponseReceived+=CaptureCover;
    }
    async void CaptureCover(object s,CoreWebView2WebResourceResponseReceivedEventArgs e){
            try{
                if(!e.Request.Uri.StartsWith("https://")||!new Uri(e.Request.Uri).Host.EndsWith(".iwara.tv"))return;
                if(e.Request.Method!="GET")return;
                string file=Thumb(e.Request.Uri);
                if(file==null)return;
                received++;
                if(e.Response.StatusCode!=200)return;
                eligible++;
                var headers=e.Response.Headers;
                string type=headers.GetHeader("Content-Type").Split(';')[0].Trim().ToLowerInvariant();
                string cache=headers.Contains("Cache-Control")?headers.GetHeader("Cache-Control").ToLowerInvariant():"";
                var age=Regex.Match(cache,@"\bmax-age=(\d+)");
                policy=age.Success?IlamaLanguage.T("max-age {0} 秒",age.Groups[1].Value):IlamaLanguage.T("有効期間の指定なし");
                int seconds,length=0;
                if(!Regex.IsMatch(type,"^image/(jpeg|png|webp|avif|gif)$")||Regex.IsMatch(cache,"private|no-cache|no-store|must-revalidate")||
                  !age.Success||!Int32.TryParse(age.Groups[1].Value,out seconds)||seconds<60||headers.Contains("Set-Cookie")||
                  (headers.Contains("Content-Length")&&(!Int32.TryParse(headers.GetHeader("Content-Length"),out length)||length>2500000)))return;
                if(headers.Contains("Vary")&&!Regex.IsMatch(headers.GetHeader("Vary"),@"^(accept-encoding|accept|,|\s)+$",RegexOptions.IgnoreCase))return;
                int elapsed;
                if(headers.Contains("Age")){
                    if(!Int32.TryParse(headers.GetHeader("Age"),out elapsed)||elapsed<0)return;
                    seconds-=elapsed;
                }
                if(seconds<=0)return;
                using(var content=await e.Response.GetContentAsync()){
                    if(content==null)return;
                    var bytes=new MemoryStream();
                    byte[] block=new byte[32768];
                    int count;
                    while((count=await content.ReadAsync(block,0,block.Length))>0){
                        if(bytes.Length+count>2500000)return;
                        bytes.Write(block,0,count);
                    }
                    if(bytes.Length==0||bytes.Length>2500000||(length>0&&bytes.Length!=length))return;
                    await Task.Run(()=>StoreCover(file,type,bytes,seconds));
                    if(++stored%64==0)await Task.Run((Action)Prune);
                }
            }catch{failed++;}
    }
    class VideoState {public bool stalled{get;set;} public int width{get;set;} public int height{get;set;} public int frames{get;set;} public int drops{get;set;} public int error{get;set;} public bool playFailed{get;set;} public int pos{get;set;} public int ahead{get;set;} public int duration{get;set;} public bool waiting{get;set;} public bool paused{get;set;}}
    int resumeAt;
    static string KeyOf(string url){
        var m=Regex.Match(new Uri(url).AbsolutePath,@"^/(video/[\w-]{3,100})(?:/|$)");
        return m.Success?m.Groups[1].Value:"";
    }
    void ClearResume(){
        foreach(string f in Directory.GetFiles(positionDir,"*.pos"))File.Delete(f);
        lastVideo="";resumeAt=0;
    }
    string Clock(int seconds){return (seconds/60)+":"+(seconds%60).ToString("00");}
    async void VideoControl(bool play,bool startOnly=false){
        try{
            if(!site.IsVisible||site.Source==null||KeyOf(site.Source.AbsoluteUri)=="")return;
            if(await CheckPrompt())return;
            var scriptText=@"(()=>{
              if("+confirmation+@")return null;
              const v="+primaryVideo+@";
              if(!v)return false;
              v.preload='auto';
              if("+ (play?"true":"false") +@"){
                if(v.paused){
                  v.dataset.lumaFailed='';
                  const at=location.pathname,now=performance.now();
                  let interrupted=false;
                  const cancel=()=>interrupted=true;
                  const clear=()=>{for(const evt of ['pointerdown','keydown'])document.removeEventListener(evt,cancel,true)};
                  for(const evt of ['pointerdown','keydown'])document.addEventListener(evt,cancel,true);
                  const fail=()=>v.dataset.lumaFailed='1';
                  v.play().catch(err=>{
                    if(err.name!=='AbortError'||v.currentTime>0||interrupted){fail();return}
                    const retry=()=>{
                      if(interrupted||v.__ilamaCancel!==cancel||performance.now()-now>8000||!v.isConnected||
                         document.hidden||location.pathname!==at||!v.paused||v.currentTime>0||"+confirmation+@")return;
                      v.play().catch(fail)
                    };
                    if(v.readyState>=2)retry();else v.addEventListener('loadeddata',retry,{once:true})
                  });
                  v.__ilamaCancel=cancel;
                  v.addEventListener('playing',clear,{once:true});setTimeout(clear,8100)
                }else if("+ (startOnly?"false":"true") +@"){v.__ilamaCancel?.();v.pause()}
              }
              return true;
            })()";
            requestPlay=play;
            string url=site.Source.AbsoluteUri;
            string result=await site.ExecuteScriptAsync(scriptText);
            if(result=="null"){BlockPlayer();return;}
            bool found=result=="true";
            if(!site.IsVisible||url!=site.Source.AbsoluteUri)return;
            if(play)queuedPlay=!found&&!queuedPlay;
            status.Text=found?(play?IlamaLanguage.T("切り替え中…"):IlamaLanguage.T("先読みを要求しました")):queuedPlay?IlamaLanguage.T("準備ができ次第、再生します"):IlamaLanguage.T("プレイヤーを読み込み中です");
        }catch{}
    }
    async Task ObserveVideo(string url){
        string key=KeyOf(url);
        if(key=="")return;
        string file=Path.Combine(positionDir,Hash(key)+".pos");
        if(lastVideo!=key){
            lastVideo=key;resumeAt=0;
            if(File.Exists(file))Int32.TryParse(File.ReadAllText(file),out resumeAt);
        }
        string state=await site.ExecuteScriptAsync(@"(()=>{
          const v="+primaryVideo+@";
          if(!v)return null;
          let ahead=0;
          for(let i=0;i<v.buffered.length;i++)if(v.buffered.start(i)<=v.currentTime+.1&&v.buffered.end(i)>v.currentTime)ahead=v.buffered.end(i)-v.currentTime;
          // One callback per sample. Measure compositor delivery independently of the media clock.
          let stalled=false;
          if(v.requestVideoFrameCallback){
            const sample=v.__lumaFrame;
            if(!sample||v.paused||v.seeking||v.readyState<3||sample.done||v.currentTime<sample.time){
              if(sample&&!sample.done)v.cancelVideoFrameCallback(sample.id);
              v.__lumaFrame=null;
              if(!v.paused&&!v.seeking&&v.readyState>=3){
                const next={time:v.currentTime,clock:performance.now()};
                next.id=v.requestVideoFrameCallback(()=>next.done=true);
                v.__lumaFrame=next;
              }
            }else stalled=performance.now()-sample.clock>4000&&v.currentTime-sample.time>1;
          }
          const q=v.getVideoPlaybackQuality();return {stalled,width:v.videoWidth,height:v.videoHeight,frames:q.totalVideoFrames,drops:q.droppedVideoFrames,error:v.error?.code||0,playFailed:v.dataset.lumaFailed==='1',pos:Math.floor(v.currentTime),duration:Number.isFinite(v.duration)?Math.floor(v.duration):0,ahead:Math.floor(ahead),paused:v.paused,waiting:v.readyState<3}
        })()");
        if(!site.IsVisible||site.Source.AbsoluteUri!=url)return;
        var v=json.Deserialize<VideoState>(state);
        if(v==null){await PendingPlayer(url);return;}
        if(queuedPlay){
            queuedPlay=false;
            if(v.paused)VideoControl(true,true);
        }
        playerSecond=v.pos;playerDuration=v.duration;
        if(!pendingSave&&!saving)ShowPlayback(v);
        if(v.duration>0&&v.pos>3){
            string mark=key+"-"+(v.pos>=v.duration-3?"end":(v.pos/4).ToString());
            if(mark!=lastProgress&&(resumeAt<=0||v.pos>=resumeAt-2||v.pos>15)){
                int time=v.pos>=v.duration-3?0:v.pos;
                File.WriteAllText(file,time.ToString());lastProgress=mark;
                Post(new {play=key,seconds=time,duration=v.duration});
            }
        }
    }
    async void Resume(){
        try{
            if(site.Source==null||KeyOf(site.Source.AbsoluteUri)!=lastVideo||resumeAt<=0){status.Text=IlamaLanguage.T("保存した再生位置がありません");return;}
            if(await CheckPrompt())return;
            string result=await site.ExecuteScriptAsync("(()=>{if("+confirmation+")return false;const v="+primaryVideo+";if(!v||!(v.duration>"+resumeAt+"))return false;v.currentTime="+resumeAt+";v.play().catch(()=>v.dataset.lumaFailed='1');return true})()");
            if(result!="true")status.Text=IlamaLanguage.T("プレイヤーの準備ができてからお試しください");
        }catch{}
    }
}