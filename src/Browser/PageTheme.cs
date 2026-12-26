using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Controls;
using Microsoft.Web.WebView2.Core;

partial class Luma {
    Button readerDark,iwaraDark;
    readonly HashSet<string> originalTheme=new HashSet<string>(StringComparer.Ordinal);
    string ShadeFile {get{return Path.Combine(folder,"original-sites.txt");}}
    void LoadPageTheme(){
        try{
            if(File.Exists(ShadeFile))foreach(string line in File.ReadAllLines(ShadeFile))
                if(line.Length<=60)originalTheme.Add(line);
        }catch(IOException){}catch(UnauthorizedAccessException){}
    }
    static string ShadeKey(string host){
        if(host.EndsWith(".fanbox.cc",StringComparison.Ordinal))return "fanbox.cc";
        return host.StartsWith("www.",StringComparison.Ordinal)?host.Substring(4):host;
    }
    string ReaderHost(){
        if(tabIndex<0)return "";
        if(tabIndex<4)return tabHosts[tabIndex];
        return OutsideVideo(watchUrl)?ShadeKey(new Uri(watchUrl).Host):"";
    }
    void ShadeLabel(Button b,string host){
        if(b==null||host=="")return;
        bool on=!originalTheme.Contains(host);
        b.Content=on?IlamaLanguage.T("☾  ダーク  ON"):IlamaLanguage.T("☾  ダーク  OFF");
        b.ToolTip=on?IlamaLanguage.T("{0} の表示をサイト標準に戻す（サイトごとに保存）",host):IlamaLanguage.T("{0} の表示をダークにする（サイトごとに保存）",host);
        b.Foreground=Ink(on?"#FFBDD0":"#D1D3DF");
        b.Background=Ink(on?"#493040":"#242630");
    }
    async Task SetPageTheme(CoreWebView2 w,string host){
        if(closed||w==null||host=="")return;
        bool on=!originalTheme.Contains(host);
        try{
            // Chromium applies darkening at paint time without an inversion filter
            // on the video, cover photo, canvas or page compositor.
            await w.CallDevToolsProtocolMethodAsync("Emulation.setAutoDarkModeOverride",on?"{\"enabled\":true}":"{\"enabled\":false}");
            return;
        }catch(Exception){if(closed)return;}
        // Legacy WebView2 runtimes use a local stylesheet instead.
        if(fallbackViews.Add(w))w.DOMContentLoaded+=async(o,e)=>{
            Uri uri;
            if(!closed&&WebPage(w.Source,out uri))await FallbackShade(w,ShadeKey(uri.Host));
        };
        await FallbackShade(w,host);
    }
    readonly HashSet<CoreWebView2> fallbackViews=new HashSet<CoreWebView2>();
    async Task FallbackShade(CoreWebView2 w,string host){
        try{
            string css=originalTheme.Contains(host)?"":File.ReadAllText(Path.Combine(assets,"night.css"));
            await w.ExecuteScriptAsync(@"(()=>{const id='ilama-page-shade';document.getElementById(id)?.remove();
              const css="+json.Serialize(css)+@";if(!css||!document.head)return;
              const s=document.createElement('style');s.id=id;s.textContent=css;document.head.append(s)})()");
        }catch(Exception){}
    }
    async void TogglePageTheme(bool player){
        var host=player?"iwara.tv":ReaderHost();
        if(host=="")return;
        var view=player?site:readers[tabIndex];
        if(view==null||view.CoreWebView2==null)return;
        if(!originalTheme.Add(host))originalTheme.Remove(host);
        ShadeLabel(player?iwaraDark:readerDark,host);
        try{File.WriteAllLines(ShadeFile,originalTheme.OrderBy(x=>x));}
        catch(Exception){if(player)status.Text=IlamaLanguage.T("表示設定を保存できませんでした");else TabHint(IlamaLanguage.T("表示設定を保存できませんでした"));}
        await SetPageTheme(view.CoreWebView2,host);
    }
}
