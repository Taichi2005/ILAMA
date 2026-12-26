using System;
using System.Windows;
using System.Windows.Controls;
using System.Diagnostics;
using Microsoft.Web.WebView2.Wpf;
using System.Threading.Tasks;

partial class Luma {
    string startupKey="";
    bool retried, started, requestPlay, queuedPlay, serverRetried;
    DateTime serverFailure;
    int lastPosition=-1,waitTicks;
    Button saveVideo;
    bool awaitingConfirmation;
    // Do not activate a media element underneath a site confirmation or dialog.
    const string confirmation=@"(()=>{
        const shown=e=>e.getClientRects().length&&getComputedStyle(e).visibility!=='hidden';
        const buttons=document.querySelectorAll('button,[role=button],a.btn');
        if([...buttons].some(e=>shown(e)&&/^(?:i am over 18|i am 18 or older|.{0,12}18\s*(?:歳|才|岁|歲).{0,15}|.{0,10}成年.{0,10})[.!。 ]*$/i.test(e.innerText.trim())))return true;
        return [...document.querySelectorAll('dialog[open],[aria-modal=true],[role=dialog],.modal')].some(e=>shown(e)&&!e.closest('.video-js')&&!e.querySelector('video'));
    })()";
    void BlockPlayer(){
        awaitingConfirmation=true;queuedPlay=requestPlay=false;
        toggle.Content=IlamaLanguage.T("確認待ち");
        status.Text=IlamaLanguage.T("公式ページの確認画面に対応してから再生してください");
    }
    bool checkedAge;
    // In the directory player, use only the displayed Iwara adult acknowledgement.
    const string directoryAge=@"(()=>{
        if(self!==top||location.origin!=='https://www.iwara.tv'||!location.pathname.startsWith('/video/'))return false;
        const ok=[...document.querySelectorAll('button,[role=button],a.btn')].filter(b=>
            !b.closest('form')&&!b.matches(':disabled,[aria-disabled=true]')&&!b.hasAttribute('formaction')&&
            /^(?:i am over 18|i am 18 or older|(?:私は)?18歳以上です)[.!。 ]*$/i.test(b.innerText.trim())&&
            b.getClientRects().length&&getComputedStyle(b).visibility==='visible'&&(!b.href||b.getAttribute('href')==='#'));
        if(ok.length!==1)return false;
        const b=ok[0],r=b.getBoundingClientRect();
        if(!b.contains(document.elementFromPoint(r.x+r.width/2,r.y+r.height/2)))return false;
        b.click();return true;
    })()";
    async Task<bool> CheckPrompt(){
        if(!site.IsVisible||site.Source==null||!Safe(site.Source.AbsoluteUri))return true;
        var url=site.Source.AbsoluteUri;
        var result=await site.ExecuteScriptAsync(confirmation);
        if(!site.IsVisible||site.Source.AbsoluteUri!=url||result=="null")return true;
        if(result=="true"){
            if(!checkedAge&&tabReturn.IsVisible&&returnIndex>=0){
                checkedAge=true;
                if(await site.ExecuteScriptAsync(directoryAge)=="true")return true;
                if(!site.IsVisible||site.Source.AbsoluteUri!=url)return true;
            }
            BlockPlayer();
            Pause();
            return true;
        }
        if(awaitingConfirmation){awaitingConfirmation=false;toggle.Content=IlamaLanguage.T("▶ 再生");navigation.Restart();}
        return false;
    }
    const string primaryVideo=@"[...document.querySelectorAll('video')].filter(v=>!v.closest('.vjs-preview')&&v.getClientRects().length).sort((a,b)=>b.clientWidth*b.clientHeight-a.clientWidth*a.clientHeight)[0]";
    void BeginStartup(string url,bool reset){
        if(!Safe(url))return;
        string key=KeyOf(url);
        Prioritize(key);
        if(key!=startupKey||reset){retried=false;startupKey=key;started=false;requestPlay=queuedPlay=serverRetried=false;}
        checkedAge=false;lastPosition=-1;waitTicks=0;connection="";connectionKind=0;awaitingConfirmation=false;
        navigation.Restart();
        ControlsForVideo(key!="");
        if(key!="")toggle.Content=IlamaLanguage.T("▶ 再生");
    }
    const string blankPlayer=@"location.origin==='https://www.iwara.tv'&&document.readyState==='complete'&&
        document.querySelector('#app')?.innerText.trim()===''&&!document.querySelector('video,form,dialog[open],[aria-modal=true],[role=dialog]')&&
        ![...document.querySelectorAll('iframe')].some(f=>f.clientWidth>10&&f.clientHeight>10&&getComputedStyle(f).visibility!=='hidden')";
    async Task<bool> TryRecovery(string url){
        var page=activePage;
        int ticket=tabTicket;
        if(page==null||page.Kind!=OfficialTab||page.Recovered||site!=primarySite||!tabReturn.IsVisible||returnIndex<0||
           !url.StartsWith(root+"video/",StringComparison.Ordinal)||KeyOf(url)==""||
           await site.ExecuteScriptAsync(blankPlayer)!="true"||ticket!=tabTicket||closed)return false;
        var view=new WebView2CompositionControl();
        var old=page.View;
        var box=(Grid)old.Parent;
        try{
            box.Children.Insert(box.Children.IndexOf(old),view);
            var env=old.CoreWebView2.Environment;
            await view.EnsureCoreWebView2Async(env);
            ShowPart(view,false);
            await PreparePlayer(view.CoreWebView2,env);
            if(closed||ticket!=tabTicket||!site.IsVisible||site.Source.AbsoluteUri!=url||
               await site.ExecuteScriptAsync(blankPlayer)!="true"||ticket!=tabTicket||closed||site.Source.AbsoluteUri!=url||saving||pendingSave)return false;
            // A recovered player belongs to its tab for the rest of its lifetime.
            old.CoreWebView2.IsMuted=true;
            old.CoreWebView2.Stop();ShowPart(old,false);
            site=primarySite=page.View=view;page.Recovered=true;
            ObservePage(page);
            if(old!=idlePlayer)ReleaseView(old);
            site.CoreWebView2.IsMuted=activePage!=null&&activePage.Muted;
            ShowPart(site,true);
            bool pendingPlay=queuedPlay;
            BeginStartup(url,true);retried=true;queuedPlay=pendingPlay;
            status.Text=IlamaLanguage.T("同じログイン環境で再生画面を開き直しています");
            site.CoreWebView2.Navigate(root+KeyOf(url));site.Focus();
            return true;
        }catch{return false;}
        finally{if(page.View!=view)ReleaseView(view);}
    }
    void ManualRetry(){
        if(site.Source==null)return;
        BeginStartup(site.Source.AbsoluteUri,true);
        status.Text=IlamaLanguage.T("読み込み直しています…");
        site.CoreWebView2.Stop();site.Reload();
    }
    void External(){
        if(IlamaLanguage.Isolated)return;
        if(site.Source==null||!Safe(site.Source.AbsoluteUri))return;
        string key=KeyOf(site.Source.AbsoluteUri);
        if(key=="")return;
        if(active.proxy!=""&&MessageBox.Show(this,IlamaLanguage.T("外部ブラウザには ILAMAのプロキシ設定は適用されません。開きますか？"),IlamaLanguage.T("外部ブラウザ"),MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
        try{Process.Start(new ProcessStartInfo(root+key){UseShellExecute=true});}catch{status.Text=IlamaLanguage.T("ブラウザを開けませんでした");}
    }
    async Task PendingPlayer(string url){
        int sec=(int)navigation.Elapsed.TotalSeconds;
        if(connection!=""){
            status.Text=connection;
            if(!serverRetried&&!started&&!saving&&!pendingSave&&connectionKind==500&&(DateTime.UtcNow-serverFailure).TotalSeconds>=6){
                serverRetried=retried=true;connection="";connectionKind=0;navigation.Restart();site.Reload();
            }
            return;
        }
        string state=await site.ExecuteScriptAsync(@"(()=>{
            const root=document.querySelector('#app');
            if(document.querySelector('iframe[src*=""youtube""],iframe[src*=""vimeo""]'))return 'embed';
            if(document.querySelector('input[type=password],form[action*=login]'))return 'login';
            if(document.querySelector('.vjs-big-play-button'))return 'button';
            return root&&root.innerText.trim().length>20?'page':'shell';
        })()");
        if(!site.IsVisible||site.Source.AbsoluteUri!=url)return;
        if(state=="\"login\""){status.Text=IlamaLanguage.T("ログインが必要です");return;}
        if(state=="\"embed\""){status.Text=IlamaLanguage.T("埋め込みプレイヤーで再生してください");return;}
        if(state=="\"button\""){
            status.Text=IlamaLanguage.T("公式プレイヤーの ▶ で再生できます");
            if(queuedPlay){
                queuedPlay=false;
                await site.ExecuteScriptAsync("if(!"+confirmation+")document.querySelector('.vjs-big-play-button')?.click()");
            }
            return;
        }
        // Only a verified empty app shell merits replacing a renderer.
        // Slow loading, a paused player or an empty buffer are not failures.
        if(!retried&&!started&&sec>=12&&state=="\"shell\""&&!saving&&!pendingSave){
            if(await TryRecovery(url))return;
            if(closed||!site.IsVisible||site.Source.AbsoluteUri!=url)return;
        }
        status.Text=IlamaLanguage.T("{0}{1} {2} 秒{3}",retried?IlamaLanguage.T("再接続後 "):"",state=="\"shell\""?IlamaLanguage.T("サイトを起動中"):IlamaLanguage.T("動画の応答待ち"),sec,retried&&sec>=12?IlamaLanguage.T("　外部で開くこともできます"):"");
    }
    void ShowPlayback(VideoState v){
        metric.Text=v.width>0?IlamaLanguage.T("{0} × {1}   •   {2} フレーム   /   欠落 {3}",v.width,v.height,v.frames-v.drops,v.drops):IlamaLanguage.T("映像を準備中");
        if(v.pos>0)started=true;
        if(v.ahead>=3||v.error!=0||v.pos>0&&!v.waiting)videoPriority=DateTime.MinValue;
        else if(!v.paused&&v.waiting&&v.ahead==0&&navigation.Elapsed.TotalSeconds<12)
            videoPriority=DateTime.UtcNow.AddSeconds(1);
        toggle.Content=v.paused?IlamaLanguage.T("▶ 再生"):IlamaLanguage.T("Ⅱ 一時停止");
        if(!v.paused&&v.waiting&&lastPosition==v.pos)waitTicks++;else waitTicks=0;
        lastPosition=v.pos;
        if(v.error!=0){
            status.Text=v.error==2?IlamaLanguage.T("動画の通信エラー　再読込してください"):v.error==3?IlamaLanguage.T("映像のデコード失敗　画質を変更してください"):v.error==4?IlamaLanguage.T("この形式では再生できません"):IlamaLanguage.T("再生が中断されました");
            return;
        }
        if(requestPlay&&!v.paused)requestPlay=false;
        if(requestPlay&&v.paused&&v.playFailed){status.Text=IlamaLanguage.T("公式プレイヤーの ▶ を押してください");requestPlay=false;return;}
        status.Text=IlamaLanguage.T("{0}　{1} / {2}　先読み {3} 秒{4}",v.waiting?IlamaLanguage.T("読み込み中"):v.paused?IlamaLanguage.T("一時停止"):IlamaLanguage.T("再生中"),Clock(v.pos),Clock(v.duration),v.ahead,resumeAt>0?IlamaLanguage.T("　前回 {0}",Clock(resumeAt)):"");
        if(v.stalled)status.Text=IlamaLanguage.T("映像の更新が止まっています。再読込か画質変更をお試しください");
        if(waitTicks>8)status.Text+=IlamaLanguage.T("　画質を下げるか再読込してください");

    }
}
