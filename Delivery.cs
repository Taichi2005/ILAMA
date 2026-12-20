using System;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;
partial class Luma {
    // No speculative video downloads. Only the selected title's official
    // player chooses the rendition and starts streaming.
    DateTime videoPriority;
    string priorityKey="";
    async Task YieldToVideo(){
        while(!closed&&!cancel&&site.IsVisible&&DateTime.UtcNow<videoPriority)await Task.Delay(180);
        if(closed||cancel)throw new OperationCanceledException();
    }
    void Prioritize(string key){
        if(key==""||key==priorityKey)return;
        priorityKey=key;videoPriority=DateTime.UtcNow.AddSeconds(9);
    }
    async Task InstallDelivery(CoreWebView2 w){
        await w.AddScriptToExecuteOnDocumentCreatedAsync(@"(()=>{
          if(self!==top||location.origin!=='https://www.iwara.tv')return;
          const videoPage=()=>location.pathname.startsWith('/video/');
          const origins=new Set();
          function warm(host){
            if(!document.head||origins.has(host)||!videoPage())return;
            origins.add(host);
            const link=document.createElement('link');
            link.rel='preconnect';link.href='https://'+host;link.crossOrigin='anonymous';
            document.head.append(link)
          }
          const start=()=>{warm('api.iwara.tv');warm('filesq.iwara.tv')};
          if(document.head)start();
          else{
            const observer=new MutationObserver(()=>{if(document.head){observer.disconnect();start()}});
            observer.observe(document,{childList:true,subtree:true})
          }
          // Leave source ownership and adaptive quality changes to the player.
          // preload is only a hint. Never detach a URL or cancel a media request.
          const preview='.vjs-preview video';
          document.addEventListener('loadstart',e=>{
            const v=e.target;
            if(!videoPage()||!(v instanceof HTMLVideoElement))return;
            if(v.matches(preview)){
              if(!v.autoplay&&!v.closest(':hover.vjs-progress-control,.vjs-progress-control:focus-within'))v.preload='none';
            }else if(v.clientWidth>=360&&v.getClientRects().length&&v.preload!=='auto')v.preload='auto';
          },true);
          function showPreview(e){
            const v=e.target.closest?.('.vjs-progress-control')?.querySelector(preview);
            if(videoPage()&&v&&v.preload==='none')v.preload='metadata'
          }
          for(const event of ['pointerenter','focusin','pointerdown'])document.addEventListener(event,showPreview,true);
        })()");
    }
}
