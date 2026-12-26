using System;
using System.Windows;
using System.Windows.Controls;
using System.IO;
using System.Diagnostics;
using System.Windows.Media;
using System.Text.RegularExpressions;
partial class Luma{
    class Credit{public string url{get;set;} public string kind{get;set;} public string id{get;set;} public string service{get;set;}}
    Button links;
    readonly StackPanel list=new StackPanel{Margin=new Thickness(15,6,15,12)};
    readonly ScrollViewer drawer=new ScrollViewer{Width=316,Background=Ink("#1D1D2B"),VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
    string creditScript,creditKey="",lastCredit="";
    DateTime nextCredit;
    void PrepareLinks(DockPanel frame){
        drawer.Content=list;DockPanel.SetDock(drawer,Dock.Right);
        frame.Children.Add(drawer);CloseLinks();
    }
    void CloseLinks(){ShowPart(drawer,false);}
    void ResetLinks(){
        CloseLinks();creditKey=lastCredit="";nextCredit=DateTime.MinValue;
        if(links!=null)links.Content=IlamaLanguage.T("作者リンク");
        list.Children.Clear();
    }
    void ToggleLinks(){
        if(drawer.IsVisible){CloseLinks();return;}
        ShowPart(drawer,true);
        if(list.Children.Count==0)DisplayCredits(new Credit[0]);
        FindCredits(true);
    }
    async void FindCredits(bool force){
        if(screen!=null||!site.IsVisible||awaitingConfirmation||SourceKey()=="")return;
        if(!force&&DateTime.UtcNow<nextCredit)return;
        nextCredit=DateTime.UtcNow.AddSeconds(drawer.IsVisible?3:8);
        string key=SourceKey();
        try{
            if(creditScript==null)creditScript=File.ReadAllText(Path.Combine(assets,"credits.js"));
            string raw=await site.ExecuteScriptAsync(creditScript+"(document)");
            if(!site.IsVisible||key!=SourceKey()||raw==lastCredit||raw.Length>160000)return;
            var items=json.Deserialize<Credit[]>(raw);
            if(items==null||items.Length>36)return;
            lastCredit=raw;creditKey=key;
            links.Content=IlamaLanguage.T("作者リンク")+(items.Length==0?"":"  "+items.Length);
            DisplayCredits(items);
        }catch{if(force)status.Text=IlamaLanguage.T("概要欄の読み込み後にお試しください");}
    }
    TextBlock LabelFor(string text,double size,string color){
        return new TextBlock{Text=text,TextWrapping=TextWrapping.Wrap,FontSize=size,Foreground=Ink(color),Margin=new Thickness(3,4,3,5)};
    }
    void DisplayCredits(Credit[] items){
        list.Children.Clear();
        var row=new WrapPanel();
        list.Children.Add(row);row.Children.Add(LabelFor(IlamaLanguage.T("概要欄のリンク"),18,"#FFFFFF"));
        Small(row,IlamaLanguage.T("更新"),()=>{nextCredit=DateTime.MinValue;FindCredits(true);});
        Small(row,"×",CloseLinks).ToolTip=IlamaLanguage.T("閉じる");
        list.Children.Add(LabelFor(items.Length==0?IlamaLanguage.T("リンクが見つかりません。概要欄を展開して「更新」を押してください。"):IlamaLanguage.T("開く前に表示先をご確認ください。外部サイトは既定ブラウザで開きます。"),12,"#BABACF"));
        foreach(var item in items){
            Uri u;
            if(item==null||!Uri.TryCreate(item.url,UriKind.Absolute,out u)||u.Scheme!="https"||!u.IsDefaultPort||u.UserInfo!=""||u.HostNameType!=UriHostNameType.Dns||item.url.Length>1800)continue;
            var box=new StackPanel{Margin=new Thickness(9)};
            list.Children.Add(new Border{CornerRadius=new CornerRadius(10),Background=Ink("#29293B"),Margin=new Thickness(0,5,0,5),Child=box});
            // The injected script returns two fixed semantic labels; retain URL, service and IDs verbatim.
            string kind=item.kind=="完全版"?IlamaLanguage.T("完全版"):item.kind=="続き"?IlamaLanguage.T("続き"):"";
            string label=(kind==""?"":kind+"   /   ")+item.service+"  "+item.id;
            box.Children.Add(LabelFor(label,15,item.kind==""?"#F5F3FF":"#FFB5D2"));
            box.Children.Add(LabelFor(u.IdnHost,13,"#98E8D7"));
            var address=LabelFor(u.PathAndQuery+u.Fragment,12,"#CCCCDE");
            address.MaxHeight=48;address.ToolTip=u.AbsoluteUri;box.Children.Add(address);
            var buttons=new WrapPanel();box.Children.Add(buttons);
            var key=creditKey;
            Small(buttons,Safe(u.AbsoluteUri)?IlamaLanguage.T("開く"):IlamaLanguage.T("開く ↗"),()=>{
                if(IlamaLanguage.Isolated||key!=SourceKey())return;
                if(Safe(u.AbsoluteUri)){Navigate(u.AbsoluteUri);return;}
                bool known=Regex.IsMatch(u.IdnHost,@"^(?:(?:www\.)?(?:patreon\.com|twitter\.com|x\.com|pixiv\.net|fantia\.jp)|[a-z0-9-]+\.fanbox\.cc)$",RegexOptions.IgnoreCase);
                if((!known||active.proxy!="")&&MessageBox.Show(this,IlamaLanguage.T("既定ブラウザで開きます。ILAMAのプロキシ設定は適用されません。\n\n{0}",u.AbsoluteUri),IlamaLanguage.T("リンク先の確認"),MessageBoxButton.OKCancel)!=MessageBoxResult.OK)return;
                try{Process.Start(new ProcessStartInfo(u.AbsoluteUri){UseShellExecute=true});}catch{status.Text=IlamaLanguage.T("ブラウザを開けませんでした");}
            },true).ToolTip=u.AbsoluteUri;
            Small(buttons,IlamaLanguage.T("URL コピー"),()=>CopyCredit(u.AbsoluteUri));
            if(!String.IsNullOrEmpty(item.id))Small(buttons,IlamaLanguage.T("ID コピー"),()=>CopyCredit(item.id.Replace("ID ","")));
        }
    }
    void CopyCredit(string value){
        try{Clipboard.SetText(value);status.Text=IlamaLanguage.T("コピーしました");}catch{status.Text=IlamaLanguage.T("コピーできませんでした");}
    }
}
