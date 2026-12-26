using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

partial class Luma {
    int pageNumber;
    long limitedResources;
    readonly Queue<string> recentNavigation=new Queue<string>();
    static string Category(Uri address){
        if(address==null)return IlamaLanguage.T("対象外");
        string service=ShadeKey(address.Host);
        if(services.ContainsKey(service))return service;
        if(service=="iwara.tv")return "Iwara";
        int directory=Array.IndexOf(tabHosts,address.Host);
        if(directory>=0)return tabNames[directory];
        switch(address.Host){
            case "accounts.pixiv.net":case "oauth.secure.pixiv.net":case "www.pixiv.net":return "pixiv";
            case "account.nicovideo.jp":return IlamaLanguage.T("ニコニコ認証");
            case "accounts.google.com":return "Google";
            case "appleid.apple.com":return "Apple";
        }
        return IlamaLanguage.T("外部");
    }
    static string PlaceText(Place place){
        switch(place){
            case Place.Work:return IlamaLanguage.T("作品");
            case Place.Browse:return IlamaLanguage.T("サイト");
            case Place.Account:return IlamaLanguage.T("ログイン");
            case Place.Club:return IlamaLanguage.T("クラブ");
            default:return IlamaLanguage.T("停止");
        }
    }
    // Bounded, local and volatile. Only enums, fixed labels and counts enter this buffer.
    void NoteRoute(PageTab page,string summary){
        if(page==null||closed)return;
        if(recentNavigation.Count>=120)recentNavigation.Dequeue();
        recentNavigation.Enqueue(DateTime.Now.ToString("HH:mm:ss")+"  #"+page.Sequence+"  "+summary);
    }
    void RecordRoute(PageTab page,Intent action,Place result,Uri address){
        string kind=(action&Intent.Popup)!=0?IlamaLanguage.T("別窓"):(action&Intent.Redirect)!=0?IlamaLanguage.T("転送"):
            (action&Intent.History)!=0?IlamaLanguage.T("履歴"):(action&Intent.SameDocument)!=0?IlamaLanguage.T("画面内"):
            (action&Intent.User)!=0?IlamaLanguage.T("操作"):IlamaLanguage.T("移動");
        if(page.Kind<4||page.Kind==OfficialTab){
            NoteRoute(page,kind+"  "+Category(address)+"  "+(result==Place.Denied?IlamaLanguage.T("移動を保留"):IlamaLanguage.T("表示")));
            return;
        }
        if((action&(Intent.Popup|Intent.Redirect|Intent.History|Intent.SameDocument|Intent.User))==0&&ServiceHost(new Uri(page.Address),address))kind=IlamaLanguage.T("サイト内の自動移動");
        NoteRoute(page,((action&Intent.Hidden)!=0?IlamaLanguage.T("裏 "):"")+kind+"  "+Category(address)+"  "+
           PlaceText(page.Nav.Current)+" → "+PlaceText(result));
    }
    void RecordResult(PageTab page,bool ok,int code){
        NoteRoute(page,(ok?IlamaLanguage.T("文書の読込完了"):IlamaLanguage.T("文書の読込失敗"))+(code>0?"  HTTP "+code:""));
    }
    string BrowserReport(){
        return IlamaLanguage.T("ILAMA {0}   タブ {1}{2}\r\n広告・計測 {3} 件   外部素材 {4} 件\r\n\r\n",typeof(Luma).Assembly.GetName().Version.ToString(2),pages.Count,
          activePage==null?"":IlamaLanguage.T("   選択 #{0}",activePage.Sequence),blocked,limitedResources)+
          (recentNavigation.Count==0?IlamaLanguage.T("まだ記録はありません"):String.Join("\r\n",recentNavigation.Reverse()));
    }
    void ShowBrowserReport(){
        var panel=MenuAt(tabMenu,440);
        Heading(panel,IlamaLanguage.T("ブラウザ診断　・　新しい順　　　Ctrl + Shift + D"));
        var report=new TextBox{Text=BrowserReport(),IsReadOnly=true,FontSize=13,Background=Ink("#14151D"),
            Foreground=Ink("#E4E5F0"),BorderThickness=new Thickness(0),Padding=new Thickness(7),
            Height=Math.Max(110,Math.Min(285,ActualHeight-305)),TextWrapping=TextWrapping.Wrap,
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        panel.Children.Add(report);
        Heading(panel,IlamaLanguage.T("起動中の直近120件　・　URL、作品名、入力内容は記録しません"));
        Option(panel,IlamaLanguage.T("最新の状態に更新"),ShowBrowserReport);
        Option(panel,IlamaLanguage.T("診断内容をコピー"),()=>{
            try{Clipboard.SetText(BrowserReport());}
            catch(System.Runtime.InteropServices.COMException){MessageBox.Show(this,IlamaLanguage.T("コピーできませんでした。もう一度お試しください。"),"ILAMA");}
        });
        Option(panel,IlamaLanguage.T("移動記録をクリア"),()=>{recentNavigation.Clear();ShowBrowserReport();});
    }
}
