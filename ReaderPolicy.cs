using System;
using System.Text.RegularExpressions;
using Microsoft.Web.WebView2.Core;

partial class Luma {
    static void TrackRanking(CoreWebView2 w){
        w.WebResourceResponseReceived+=async(s,e)=>{
            try{
                int code=e.Response.StatusCode;
                if(code<400||code>=600||!w.Source.StartsWith("https://ero-mmd.com/ranking/"))return;
                Uri u;
                if(!WebPage(e.Request.Uri,out u)||u.Host!="ero-mmd.com"||!u.AbsolutePath.TrimEnd('/').EndsWith("/widget"))return;
                await w.ExecuteScriptAsync("if(location.pathname==='/ranking/')window.dispatchEvent(new CustomEvent('ilama:rankingStatus',{detail:"+code+"}))");
            }catch(ObjectDisposedException){}catch(InvalidOperationException){}catch(System.Runtime.InteropServices.COMException){}
        };
    }
    async void AiPrompt(CoreWebView2 w,int ticket,int visit){
        const string script=@"(()=>{
          if(self!==top||location.origin!=='https://www.iwara.ai'||!location.pathname.startsWith('/video/'))return 'stop';
          const overlay=document.querySelector('.adultWarning');
          if(!overlay)return 'wait';
          const choices=[...overlay.querySelectorAll('button')].filter(b=>b.getClientRects().length&&!b.disabled&&!b.form&&!b.closest('a,form')&&!b.hasAttribute('formaction'));
          const ok=choices.filter(b=>/^(?:I am over 18|18歳以上です|私は18歳以上です)$/i.test(b.innerText.trim()));
          if(choices.length!==2||ok.length!==1||!choices.some(b=>/^(?:Go back|戻る)$/i.test(b.innerText.trim())))return 'stop';
          const r=ok[0].getBoundingClientRect();
          if(!ok[0].contains(document.elementFromPoint(r.x+r.width/2,r.y+r.height/2)))return 'wait';
          ok[0].click();return 'clicked';
        })()";
        try{
            for(int n=0;n<25;n++){
                if(closed||tabIndex!=4||ticket!=tabTicket||postVisit!=visit||InSubpage||servicePage||!tabSurface.IsVisible)return;
                if(await w.ExecuteScriptAsync(script)!="\"wait\"")return;
                await System.Threading.Tasks.Task.Delay(360);
            }
        }catch{}
    }
}
