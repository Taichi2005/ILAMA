using System;
using System.Threading;
using System.Windows;
using Tray=System.Windows.Forms;

partial class Luma {
    // Open the running library rather than creating a second background sync client.
    static void RunDesktop(){
        string suffix=IlamaLanguage.Isolated?".i18n-test":"";
        using(var signal=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\ILAMA.Desktop.Activate.v1"+suffix)){
            bool first;
            using(var gate=new Mutex(true,@"Local\ILAMA.Desktop.Instance.v1"+suffix,out first)){
                if(!first){signal.Set();return;}
                try{
                    var app=new Application();
                    var window=new Luma();
                    app.SessionEnding+=(s,e)=>window.quitting=true;
                    var listen=ThreadPool.RegisterWaitForSingleObject(signal,(s,t)=>{
                        if(!window.Dispatcher.HasShutdownStarted)
                            window.Dispatcher.BeginInvoke(new Action(window.RestoreDesktop));
                    },null,Timeout.Infinite,false);
                    try{app.Run(window);}finally{listen.Unregister(null);}
                }finally{gate.ReleaseMutex();}
            }
        }
    }
    Tray.NotifyIcon tray;
    System.Drawing.Icon trayImage;
    bool readyToPark,quitting;
    bool ShouldPark(){
        return !IlamaLanguage.Isolated&&readyToPark&&!closed&&!quitting&&desired!=null&&desired.tray&&Park();
    }
    bool Park(){
        if(IlamaLanguage.Isolated)return false;
        if(!readyToPark||closed||quitting)return false;
        if(saving||pendingSave){Post(new {note=IlamaLanguage.T("保存が終わってからお試しください")});return false;}
        try{
            if(tray==null){
                trayImage=new System.Drawing.Icon(System.IO.Path.Combine(assets,"ilama.ico"),32,32);
                var menu=new Tray.ContextMenuStrip();
                menu.Items.Add(IlamaLanguage.T("ILAMA を開く"),null,(s,e)=>RestoreDesktop());
                menu.Items.Add(IlamaLanguage.T("終了"),null,(s,e)=>{
                    RestoreDesktop();quitting=true;
                    try{Close();}finally{quitting=false;}
                });
                tray=new Tray.NotifyIcon{Text=IlamaLanguage.T("ILAMA　クリックで開く"),Icon=trayImage,ContextMenuStrip=menu};
                tray.MouseClick+=(s,e)=>{if(e.Button==Tray.MouseButtons.Left)RestoreDesktop();};
            }
            tray.Visible=true;
            if(site.IsVisible)Pause();
            if(tabIndex==4&&readers[4]!=null&&readers[4].CoreWebView2!=null){
                readers[4].CoreWebView2.IsMuted=true;
                PauseExternal(readers[4].CoreWebView2);
            }
            Hide();return true;
        }catch{DisposeTray();return false;}
    }
    async void PauseExternal(Microsoft.Web.WebView2.Core.CoreWebView2 view){
        if(signingIn)return;
        const string pause="document.querySelectorAll('video,audio').forEach(v=>v.pause())";
        try{
            var embed=hostedPlayer;
            var top=view.ExecuteScriptAsync(pause);
            if(embed!=null&&embed.IsDestroyed()==0)await embed.ExecuteScriptAsync(pause);
            await top;
        }catch{}
    }
    void RestoreDesktop(){
        if(closed)return;
        bool hidden=!IsVisible;
        if(hidden)Show();
        if(WindowState==WindowState.Minimized)WindowState=WindowState.Normal;
        if(tray!=null)tray.Visible=false;
        if(hidden&&tabIndex==4&&readers[4]!=null&&readers[4].CoreWebView2!=null)
            readers[4].CoreWebView2.IsMuted=activePage!=null&&activePage.Muted;
        Activate();
    }
    void DisposeTray(){
        if(tray!=null){tray.Visible=false;tray.ContextMenuStrip.Dispose();tray.Dispose();tray=null;}
        if(trayImage!=null){trayImage.Dispose();trayImage=null;}
    }
}
