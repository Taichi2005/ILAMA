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
        if(address==null)return "対象外";
        string service=ShadeKey(address.Host);
        if(services.ContainsKey(service))return service;
        if(service=="iwara.tv")return "Iwara";
        int directory=Array.IndexOf(tabHosts,address.Host);
        if(directory>=0)return tabNames[directory];
        switch(address.Host){
            case "accounts.pixiv.net":case "oauth.secure.pixiv.net":case "www.pixiv.net":return "pixiv";
            case "account.nicovideo.jp":return "ニコニコ認証";
            case "accounts.google.com":return "Google";
            case "appleid.apple.com":return "Apple";
        }
        return "外部";
    }
    static string PlaceText(Place place){
        switch(place){
            case Place.Work:return "作品";
            case Place.Browse:return "サイト";
            case Place.Account:return "ログイン";
            case Place.Club:return "クラブ";
            default:return "停止";
        }
    }
    // Bounded, local and volatile. Only enums, fixed labels and counts enter this buffer.
    void NoteRoute(PageTab page,string summary){
        if(page==null||closed)return;
        if(recentNavigation.Count>=120)recentNavigation.Dequeue();
        recentNavigation.Enqueue(DateTime.Now.ToString("HH:mm:ss")+"  #"+page.Sequence+"  "+summary);
    }
    void RecordRoute(PageTab page,Intent action,Place result,Uri address){
        string kind=(action&Intent.Popup)!=0?"別窓":(action&Intent.Redirect)!=0?"転送":
            (action&Intent.History)!=0?"履歴":(action&Intent.SameDocument)!=0?"画面内":
            (action&Intent.User)!=0?"操作":"移動";
        if(page.Kind<4||page.Kind==OfficialTab){
            NoteRoute(page,kind+"  "+Category(address)+"  "+(result==Place.Denied?"移動を保留":"表示"));
            return;
        }
        if(kind=="移動"&&ServiceHost(new Uri(page.Address),address))kind="サイト内の自動移動";
        NoteRoute(page,((action&Intent.Hidden)!=0?"裏 ":"")+kind+"  "+Category(address)+"  "+
           PlaceText(page.Nav.Current)+" → "+PlaceText(result));
    }
    void RecordResult(PageTab page,bool ok,int code){
        NoteRoute(page,(ok?"文書の読込完了":"文書の読込失敗")+(code>0?"  HTTP "+code:""));
    }
    string BrowserReport(){
        return "ILAMA "+typeof(Luma).Assembly.GetName().Version.ToString(2)+"   タブ "+pages.Count+
          (activePage==null?"":"   選択 #"+activePage.Sequence)+"\r\n広告・計測 "+blocked+" 件   外部素材 "+limitedResources+" 件\r\n\r\n"+
          (recentNavigation.Count==0?"まだ記録はありません":String.Join("\r\n",recentNavigation.Reverse()));
    }
    void ShowBrowserReport(){
        var panel=MenuAt(tabMenu,440);
        Heading(panel,"ブラウザ診断　・　新しい順　　　Ctrl + Shift + D");
        var report=new TextBox{Text=BrowserReport(),IsReadOnly=true,FontSize=13,Background=Ink("#14151D"),
            Foreground=Ink("#E4E5F0"),BorderThickness=new Thickness(0),Padding=new Thickness(7),
            Height=Math.Max(110,Math.Min(285,ActualHeight-305)),TextWrapping=TextWrapping.Wrap,
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        panel.Children.Add(report);
        Heading(panel,"起動中の直近120件　・　URL、作品名、入力内容は記録しません");
        Option(panel,"最新の状態に更新",ShowBrowserReport);
        Option(panel,"診断内容をコピー",()=>{
            try{Clipboard.SetText(BrowserReport());}
            catch(System.Runtime.InteropServices.COMException){MessageBox.Show(this,"コピーできませんでした。もう一度お試しください。","ILAMA");}
        });
        Option(panel,"移動記録をクリア",()=>{recentNavigation.Clear();ShowBrowserReport();});
    }
}
