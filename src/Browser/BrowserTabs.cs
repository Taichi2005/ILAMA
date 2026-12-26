using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Media;
using System.Threading.Tasks;
using System.Collections.Generic;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

// Tabs own their WebView. The existing player and reader toolbars bind only
// to the selected view. Never reparent Chromium to reorder a tab.
partial class Luma {
    const int OfficialTab=5;
    sealed class TabGroup {
        public string Name;
        public int Color;
        public bool Folded;
    }
    sealed class PageTab {
        public int Kind;
        public string Address="",Title="",Article="",Video="",Pending="",InitialArticle="";
        public readonly Journey Nav=new Journey();
        public bool Login {get{return Nav.Current==Place.Account;}}
        public bool Service {get{return Nav.Current==Place.Browse;}}
        public bool Muted,Recovered;
        // A context-menu tab can initialize and navigate without ever becoming selected.
        public bool BackgroundOpen,BackgroundNavigationRequested,BackgroundError;
        public int Sequence;
        public int Second,Duration,IdleVersion;
        public long LastActive;
        public CoreWebView2Frame Embed;
        public WebView2CompositionControl View;
        // Only eagerly opened context-menu tabs use this permanent, clipped
        // content-viewport wrapper. The renderer never changes visual parent.
        public Grid EagerHost;
        public Task Ready;
        public PageTab Parent;
        public PlaylistQueue Queue;
        public TabGroup Group;
        public TextBlock Caption;
        public string Label {
            get{
                if(!String.IsNullOrWhiteSpace(Title))return Title;
                if(Kind==OfficialTab)return "Iwara";
                return Kind<4?tabNames[Kind]:new Uri(Address).Host;
            }
        }
    }
    sealed class ClosedTab {
        public int Kind;
        public string Address;
        public int Index;
        public TabGroup Group;
    }
    readonly List<PageTab> pages=new List<PageTab>();
    readonly List<TabGroup> groups=new List<TabGroup>();
    readonly List<ClosedTab> recentTabs=new List<ClosedTab>();
    PageTab activePage;
    long tabSequence;
    readonly WebView2CompositionControl idlePlayer=new WebView2CompositionControl();
    bool firstPlayer=true;
    readonly StackPanel strip=new StackPanel{Orientation=Orientation.Horizontal};
    readonly DockPanel tabDeck=new DockPanel{Margin=new Thickness(10,6,10,1)};
    FrameworkElement selectedChip;
    readonly ScrollViewer tabScroll=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Disabled,HorizontalScrollBarVisibility=ScrollBarVisibility.Hidden,Focusable=false};
    Button plusTab,groupMenu,tabMenu,libraryTab;
    // A compact 29 DIP inner row gives a 32 DIP chip and 34 DIP slot.
    // The close target fills the inner row; its glyph remains a separate size.
    const double TabInnerHeight=29,TabCloseTarget=TabInnerHeight,TabCloseGlyph=13;
    const double TabMinWidth=136,TabMaxWidth=196,TabScrollWidth=26;
    // Caption padding (6 + 3) + tab border (2) + tab horizontal margin (2).
    const double TabFixedWidth=TabCloseTarget+13;
    double TabLayoutFixedWidth {get{return TabDesignBaselineRequested?54:TabFixedWidth;}}
    double TabLayoutMinWidth {get{return TabDesignBaselineRequested?144:TabMinWidth;}}
    double TabLayoutMaxWidth {get{return TabDesignBaselineRequested?218:TabMaxWidth;}}
    // Two scroll buttons, each with a one-DIP margin on both sides.
    double TabLayoutScrollPairWidth {get{return TabDesignBaselineRequested?68:2*(TabScrollWidth+2);}}
    readonly string[] groupColors={"#FFACC5","#85DBC6","#A9BFFF","#FAC78E","#CDB0FF","#9BD7F8"};
    string GroupColor(TabGroup group){return group==null?"#777D93":groupColors[group.Color%groupColors.Length];}
    Button StripButton(string label,Action click,string tip,bool active=false){
        var b=Btn(label,click,active);actions.Children.Remove(b);
        b.ToolTip=tip;b.FontSize=13;b.Padding=new Thickness(10,6,10,6);
        b.Margin=new Thickness(2,1,2,1);b.MinHeight=30;
        return b;
    }
    // Compact only the tab-strip controls, not the shared menus or the
    // browser/player toolbar buttons. Keep a 13 DIP label at every locale.
    void CompactTabChrome(Button button){
        if(TabDesignBaselineRequested)return;
        button.Height=button.MinHeight=30;
        button.Padding=new Thickness(8,3,8,3);
        button.Margin=new Thickness(1);
        button.VerticalAlignment=VerticalAlignment.Center;
    }
    // Test-only reference style. The baseline flag is restricted to the
    // isolated synthetic fixture, never a user's regular tab strip.
    Button LegacyTabCloseButton(PageTab page,bool selected){
        var close=StripButton("",()=>ClosePage(page),IlamaLanguage.T("タブを閉じる　Ctrl+W"));
        close.Content=LineIcon("M 1,1 L 13,13 M 13,1 L 1,13",16);
        System.Windows.Automation.AutomationProperties.SetName(close,IlamaLanguage.T("タブを閉じる"));
        close.Width=close.Height=34;close.Margin=new Thickness(0,1,2,1);
        DockPanel.SetDock(close,Dock.Right);
        close.Padding=new Thickness(0);close.Background=Ink(selected?"#694256":"#303341");
        return close;
    }
    Button TabCloseButton(PageTab page,bool selected){
        if(TabDesignBaselineRequested)return LegacyTabCloseButton(page,selected);
        var button=StripButton("",()=>ClosePage(page),IlamaLanguage.T("タブを閉じる　Ctrl+W"));
        button.Width=button.MinWidth=TabCloseTarget;
        button.MinHeight=TabInnerHeight;button.Height=Double.NaN;
        button.Margin=new Thickness(0);button.Padding=new Thickness(0);
        button.VerticalAlignment=VerticalAlignment.Stretch;
        button.Background=Brushes.Transparent;
        // A style setter (not a local Foreground value) lets the template
        // triggers brighten the glyph on hover and press.
        button.ClearValue(Control.ForegroundProperty);
        var style=new Style(typeof(Button));
        style.Setters.Add(new Setter(Control.ForegroundProperty,Ink(selected?"#FFE0EA":"#B9BECF")));
        button.Style=style;
        button.FocusVisualStyle=null; // Explicit keyboard focus ring below.
        var glyph=new System.Windows.Shapes.Path{
            Data=Geometry.Parse("M 1,1 L 12,12 M 12,1 L 1,12"),Stretch=Stretch.Uniform,
            Width=TabCloseGlyph,Height=TabCloseGlyph,StrokeThickness=1.75,
            StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,
            StrokeLineJoin=PenLineJoin.Round,IsHitTestVisible=false
        };
        glyph.SetBinding(System.Windows.Shapes.Shape.StrokeProperty,new System.Windows.Data.Binding("Foreground"){Source=button});
        button.Content=glyph;
        System.Windows.Automation.AutomationProperties.SetName(button,IlamaLanguage.T("タブを閉じる"));
        // A transparent, rectangular root preserves the full row-height hit area.
        // Only the inset rounded surface is painted for interaction states.
        var template=new ControlTemplate(typeof(Button));
        var hit=new FrameworkElementFactory(typeof(Grid));
        hit.SetValue(Panel.BackgroundProperty,Brushes.Transparent);
        var surface=new FrameworkElementFactory(typeof(Border));
        surface.Name="CloseSurface";
        surface.SetValue(FrameworkElement.MarginProperty,new Thickness(1));
        surface.SetValue(Border.CornerRadiusProperty,new CornerRadius(6));
        surface.SetValue(Border.BackgroundProperty,new TemplateBindingExtension(Button.BackgroundProperty));
        surface.SetValue(Border.BorderBrushProperty,Brushes.Transparent);
        surface.SetValue(Border.BorderThicknessProperty,new Thickness(1.5));
        var content=new FrameworkElementFactory(typeof(ContentPresenter));
        content.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Center);
        content.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
        surface.AppendChild(content);hit.AppendChild(surface);template.VisualTree=hit;
        var hover=new Trigger{Property=IsMouseOverProperty,Value=true};
        hover.Setters.Add(new Setter(Border.BackgroundProperty,Ink(selected?"#654555":"#3B4050"),"CloseSurface"));
        hover.Setters.Add(new Setter(Control.ForegroundProperty,Brushes.White));template.Triggers.Add(hover);
        var pressed=new Trigger{Property=Button.IsPressedProperty,Value=true};
        pressed.Setters.Add(new Setter(Border.BackgroundProperty,Ink(selected?"#785266":"#4A5062"),"CloseSurface"));
        pressed.Setters.Add(new Setter(Control.ForegroundProperty,Brushes.White));template.Triggers.Add(pressed);
        var focus=new Trigger{Property=IsKeyboardFocusedProperty,Value=true};
        focus.Setters.Add(new Setter(Border.BorderBrushProperty,Ink(selected?"#FFC4D7":"#A9BFFF"),"CloseSurface"));
        template.Triggers.Add(focus);
        var disabled=new Trigger{Property=IsEnabledProperty,Value=false};
        disabled.Setters.Add(new Setter(OpacityProperty,.43));template.Triggers.Add(disabled);
        button.Template=template;
        DockPanel.SetDock(button,Dock.Right);
        return button;
    }
    void BuildTabDeck(){
        LoadSets();
        if(!TabDesignBaselineRequested)tabDeck.Margin=new Thickness(8,3,8,1);
        chromeHost.Children.Add(tabDeck);
        libraryTab=StripButton(IlamaLanguage.T("⌂  ライブラリ"),()=>ShowSite(false),IlamaLanguage.T("ライブラリを表示　Ctrl+1"));
        plusTab=StripButton("＋",()=>NewMenu(plusTab,null),IlamaLanguage.T("新しいタブ　Ctrl+T"));
        plusTab.FontSize=17;plusTab.Padding=new Thickness(9,2,9,2);
        if(TabDesignBaselineRequested)
            groupMenu=StripButton(IlamaLanguage.T("グループ ▾"),()=>GroupsMenu(groupMenu),IlamaLanguage.T("グループを作成・整理　Ctrl+Shift+G"));
        else{
            // One action, no name dialog. Named groups remain available in
            // the tab list menu and through their existing shortcut.
            groupMenu=StripButton(IlamaLanguage.T("タブをまとめる"),()=>StashTabs(),IlamaLanguage.T("開いているタブをまとめて履歴に保存する"));
            groupMenu.Background=Ink("#382B3D");groupMenu.Foreground=Ink("#FFD0DE");
        }
        tabMenu=StripButton(IlamaLanguage.T("一覧"),()=>AllMenu(),IlamaLanguage.T("タブ検索、閉じたタブの復元、ブラウザ診断"));
        CompactTabChrome(libraryTab);CompactTabChrome(tabMenu);CompactTabChrome(groupMenu);CompactTabChrome(plusTab);
        tabDeck.Children.Add(libraryTab);
        foreach(var b in new[]{tabMenu,groupMenu,plusTab}){
            DockPanel.SetDock(b,Dock.Right);tabDeck.Children.Add(b);
        }
        leftTabs=ScrollButton(false);rightTabs=ScrollButton(true);
        tabScroll.ScrollChanged+=(s,e)=>ScrollState();
        tabScroll.SizeChanged+=(s,e)=>FitTabs();
        dragClock.Tick+=(s,e)=>UpdateDrop(Mouse.GetPosition(tabScroll),true);
        tabScroll.Content=strip;tabDeck.Children.Add(tabScroll);
        tabScroll.PreviewMouseWheel+=(s,e)=>{tabScroll.ScrollToHorizontalOffset(tabScroll.HorizontalOffset-e.Delta);e.Handled=true;};
        tabDeck.Visibility=Visibility.Collapsed;
        PreviewKeyDown+=TabKeys;PaintTabs();
    }
    void TabKeys(object sender,KeyEventArgs e){
        if(e.Handled||closed)return;
        var key=e.Key==Key.System?e.SystemKey:e.Key;
        if(key==Key.Escape&&fly!=null&&fly.IsOpen){fly.IsOpen=false;e.Handled=true;return;}
        if(key==Key.Escape&&dragSource!=null){CancelDrag();e.Handled=true;return;}
        var mod=Keyboard.Modifiers;
        if(activePage!=null&&screen==null&&!e.IsRepeat){
            if(mod==ModifierKeys.Alt&&(key==Key.Left||key==Key.Right)){
                GoHistory(key==Key.Right);e.Handled=true;return;
            }
            if((mod==ModifierKeys.None&&key==Key.F5)||(mod==ModifierKeys.Control&&key==Key.R)){
                if(activePage.Kind==OfficialTab)ManualRetry();
                else if(activePage.View.CoreWebView2!=null)activePage.View.CoreWebView2.Reload();
                e.Handled=true;return;
            }
        }
        if(e.Handled||closed||e.IsRepeat||(mod&ModifierKeys.Control)==0||(mod&ModifierKeys.Alt)!=0)return;
        bool shift=(mod&ModifierKeys.Shift)!=0;
        if(key==Key.PageDown||key==Key.PageUp){
            int step=key==Key.PageUp?-1:1;
            if(shift)StepTab(step);else CyclePage(step);
        }
        else if(key==Key.D&&shift)ShowBrowserReport();
        else if(key==Key.A&&shift&&tabMenu.IsVisible)AllMenu();
        else if(e.Key==Key.T&&shift)Reopen();
        else if(e.Key==Key.T)NewMenu(plusTab,null);
        else if((e.Key==Key.W||e.Key==Key.F4)&&activePage!=null)ClosePage(activePage);
        else if(e.Key==Key.G&&shift)GroupsMenu(groupMenu);
        else if(e.Key==Key.Tab&&pages.Count>0)CyclePage(shift?-1:1);
        else if(e.Key==Key.D1&&activePage!=null)ShowSite(false);
        else return;
        e.Handled=true;
    }
    IEnumerable<PageTab> OrderedPages(){
        return groups.SelectMany(g=>pages.Where(t=>t.Group==g)).Concat(pages.Where(t=>t.Group==null));
    }
    void CyclePage(int direction){
        var order=OrderedPages().ToList();
        if(order.Count==0)return;
        int index=order.IndexOf(activePage);
        if(index<0&&direction<0)index=0;
        ActivatePage(order[(index+direction+order.Count)%order.Count]);
    }
    int tabPaintVersion;
    bool keepTabScroll;
    void PaintTabs(){keepTabScroll=false;tabPaintVersion++;PaintTabsCore();}
    void PaintTabsWithoutReveal(){
        var offset=tabScroll.HorizontalOffset;
        int version=++tabPaintVersion;
        keepTabScroll=true;
        PaintTabsCore();
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded,new Action(()=>{
            if(closed||version!=tabPaintVersion)return;
            tabScroll.ScrollToHorizontalOffset(Math.Min(offset,tabScroll.ScrollableWidth));
            keepTabScroll=false;
            if(tabDeck.IsVisible)ScrollState();
        }));
    }
    void PaintTabsCore(){
        if(closed)return;
        ShowPart(tabDeck,!fullScreen&&screen==null&&(pages.Count>0||groups.Count>0||recentTabs.Count>0||savedSets.Count>0));
        CancelDrag();strip.Children.Clear();
        libraryTab.Foreground=Ink(activePage==null?"#FFB6CC":"#D8DBE8");
        tabMenu.Content=IlamaLanguage.T("一覧  {0} ▾",pages.Count);
        if(!TabDesignBaselineRequested)groupMenu.IsEnabled=pages.Count>0&&!TabStashBusy;
        FrameworkElement current=null;
        foreach(var group in groups.Concat(new TabGroup[]{null})){
            var members=pages.Where(t=>t.Group==group).ToList();
            if(group!=null){
                var header=StripButton((group.Folded?"▸  ":"▾  ")+group.Name+"  "+members.Count,()=>{group.Folded=!group.Folded;PaintTabs();},IlamaLanguage.T("折りたたみ・展開　右クリックで編集"));
                header.Foreground=Ink(GroupColor(group));
                header.Background=Ink(activePage!=null&&activePage.Group==group?"#333345":"#20212C");
                header.MouseRightButtonUp+=(s,e)=>{e.Handled=true;EditGroupMenu(header,group);};
                header.Tag=group;CompactTabChrome(header);
                header.Content=new TextBlock{Text=header.Content.ToString(),MaxWidth=TabDesignBaselineRequested?159:144,TextTrimming=TextTrimming.CharacterEllipsis};
                header.ToolTip=IlamaLanguage.T("{0}　・　ドラッグでグループを並べ替え、右クリックで編集",group.Name);
                WireDrag(header,null,group);
                strip.Children.Add(header);
                if(group.Folded){if(members.Contains(activePage))current=header;continue;}
            }
            foreach(var page in members){
                bool on=page==activePage;
                bool legacy=TabDesignBaselineRequested;
                var row=new DockPanel();
                var box=new Border{Tag=page,Background=Ink(on?"#483040":"#21232E"),CornerRadius=new CornerRadius(legacy?7:6),
                    Margin=legacy?new Thickness(2,1,2,1):new Thickness(1),BorderThickness=new Thickness(1,1,1,2),
                    BorderBrush=Ink(group!=null?GroupColor(group):on?"#FFABC0":"#303342"),Child=row};
                var b=StripButton("",()=>ActivatePage(page),"");
                b.Background=Brushes.Transparent;
                b.Padding=legacy?new Thickness(6,4,2,4):new Thickness(6,2,3,2);
                b.MinHeight=legacy?34:TabInnerHeight;
                if(!legacy)b.Margin=new Thickness(0);
                b.Foreground=Ink(on?"#FFE0EA":"#C2C6D6");
                var caption=page.Caption=new TextBlock{Width=192-TabLayoutFixedWidth,FontWeight=on?FontWeights.SemiBold:FontWeights.Normal,TextTrimming=TextTrimming.CharacterEllipsis};
                b.Content=caption;BindCaption(page);
                b.SetBinding(ToolTipProperty,new System.Windows.Data.Binding("ToolTip"){Source=caption});
                var close=TabCloseButton(page,on);
                row.Children.Add(close);row.Children.Add(b);
                b.MouseRightButtonUp+=(s,e)=>{e.Handled=true;PageMenu(b,page);};
                b.PreviewMouseDown+=(s,e)=>{if(e.ChangedButton==MouseButton.Middle){e.Handled=true;ClosePage(page);}};
                WireDrag(b,page,null);
                strip.Children.Add(box);
                if(on)current=box;
            }
        }
        selectedChip=current;FitTabs();TabStashTabsChanged();
    }
    void RevealSelected(){
        if(keepTabScroll)return;
        int version=tabPaintVersion;
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded,new Action(()=>{
            if(keepTabScroll||version!=tabPaintVersion)return;
            if(!closed&&tabDeck.IsVisible)ScrollState();
            var chip=selectedChip;
            if(closed||chip==null||!chip.IsVisible||tabScroll.ViewportWidth<=0)return;
            var x=chip.TranslatePoint(new Point(),strip).X;
            double left=tabScroll.HorizontalOffset,right=left+tabScroll.ViewportWidth;
            if(x<left)tabScroll.ScrollToHorizontalOffset(Math.Max(0,x-4));
            else if(x+chip.ActualWidth>right)tabScroll.ScrollToHorizontalOffset(x+chip.ActualWidth-tabScroll.ViewportWidth+4);
        }));
    }
    static string BackgroundTabRetryText(){return IlamaLanguage.T("タブを開けませんでした。再度選択してください");}
    void BindCaption(PageTab page){
        if(page.Caption==null)return;
        page.Caption.Text=page.Muted?IlamaLanguage.T("消音  {0}",page.Label):page.Label;
        page.Caption.ToolTip=IlamaLanguage.T("{0}\n右クリックでグループ移動・複製・消音",page.Label);
        if(page.BackgroundError)page.Caption.ToolTip=page.Caption.ToolTip+"\n"+BackgroundTabRetryText();
    }
    void MovePage(PageTab page,TabGroup group,PageTab before=null,bool after=false){
        if(page==null||!pages.Contains(page)||page==before)return;
        pages.Remove(page);page.Group=group;
        if(group!=null)group.Folded=false;
        int pos=pages.IndexOf(before);
        if(pos<0)pages.Add(page);else pages.Insert(pos+(after?1:0),page);
        PaintTabs();
    }
    System.Windows.Controls.Primitives.Popup fly;
    StackPanel MenuAt(FrameworkElement anchor,double panelWidth=271){
        if(fly!=null)fly.IsOpen=false;
        var items=new StackPanel();
        fly=new System.Windows.Controls.Primitives.Popup{PlacementTarget=anchor.IsVisible?anchor:(UIElement)this,StaysOpen=false,
            Placement=anchor.IsVisible?System.Windows.Controls.Primitives.PlacementMode.Bottom:System.Windows.Controls.Primitives.PlacementMode.Center,
            AllowsTransparency=true,VerticalOffset=4,Child=new Border{Background=Ink("#20212B"),BorderThickness=new Thickness(1),BorderBrush=Ink("#454755"),
            CornerRadius=new CornerRadius(11),Padding=new Thickness(7),Child=new ScrollViewer{Content=items,Width=panelWidth,MaxHeight=Math.Max(210,Math.Min(485,ActualHeight-90)),VerticalScrollBarVisibility=ScrollBarVisibility.Auto}}};
        var menu=fly;
        if(anchor.IsVisible){
            double left=anchor.TranslatePoint(new Point(),this).X;
            menu.HorizontalOffset=Math.Min(0,ActualWidth-left-panelWidth-38);
        }
        items.PreviewKeyDown+=(s,e)=>{
            if(e.Key==Key.Escape){menu.IsOpen=false;e.Handled=true;}
            if(e.Key==Key.Down||e.Key==Key.Up){
                var children=items.Children.OfType<Control>().Where(x=>x.IsVisible).ToList();
                if(children.Count>0){
                    int at=children.IndexOf(Keyboard.FocusedElement as Control);
                    var next=children[(at+(e.Key==Key.Down?1:-1)+children.Count)%children.Count];
                    next.Focus();next.BringIntoView();e.Handled=true;
                }
            }
        };
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded,new Action(()=>{
            if(menu!=fly||!menu.IsOpen)return;
            var first=(Control)items.Children.OfType<TextBox>().FirstOrDefault()??items.Children.OfType<Control>().FirstOrDefault();
            if(first!=null)first.Focus();
        }));
        fly.IsOpen=true;
        return items;
    }
    void Heading(StackPanel panel,string title){
        panel.Children.Add(new TextBlock{Text=title,Foreground=Ink("#ADB2C6"),FontSize=12,Margin=new Thickness(10,6,6,5),TextWrapping=TextWrapping.Wrap});
    }
    Button Option(StackPanel panel,string text,Action action,string tint="#E4E5EF"){
        var b=StripButton("",()=>{fly.IsOpen=false;action();},text);
        b.Content=new TextBlock{Text=text,MaxWidth=222,TextWrapping=TextWrapping.Wrap};
        b.Foreground=Ink(tint);panel.Children.Add(b);return b;
    }
    void NewMenu(FrameworkElement anchor,TabGroup group){
        var panel=MenuAt(anchor);
        Heading(panel,group==null?IlamaLanguage.T("新しいタブ"):IlamaLanguage.T("{0} に追加",group.Name));
        Option(panel,IlamaLanguage.T("Iwara  ホーム"),()=>NewPage(OfficialTab,root,group));
        Option(panel,IlamaLanguage.T("Iwara  動画一覧"),()=>NewPage(OfficialTab,root+"videos",group));
        foreach(var i in Enumerable.Range(0,4))Option(panel,tabNames[i],()=>NewPage(i,TabRoot(i),group));
        Option(panel,IlamaLanguage.T("＋  グループを作成"),()=>EditGroup(null,null),"#FFB3CD");
    }
    void PageMenu(FrameworkElement anchor,PageTab page){
        var panel=MenuAt(anchor);
        Heading(panel,page.Label);
        Option(panel,IlamaLanguage.T("このタブをまとめる"),()=>StashTabs(page),"#FFB3CD");
        Option(panel,IlamaLanguage.T("タブを複製"),()=>Duplicate(page));
        if(page.Kind>=4)Option(panel,page.Muted?IlamaLanguage.T("消音を解除"):IlamaLanguage.T("このタブを消音"),()=>{
            page.Muted=!page.Muted;
            if(activePage==page&&page.View.CoreWebView2!=null)(page.Kind==OfficialTab?site:page.View).CoreWebView2.IsMuted=page.Muted;
            PaintTabs();
        });
        Heading(panel,IlamaLanguage.T("グループへ移動"));
        Option(panel,IlamaLanguage.T("＋  新しいグループ"),()=>EditGroup(null,page),"#FFB3CD");
        foreach(var g in groups)Option(panel,(g==page.Group?"✓  ":"●  ")+g.Name,()=>MovePage(page,g),GroupColor(g));
        if(page.Group!=null)Option(panel,IlamaLanguage.T("グループから外す"),()=>MovePage(page,null));
        Option(panel,IlamaLanguage.T("閉じる    Ctrl+W"),()=>ClosePage(page));
    }
    void GroupsMenu(FrameworkElement anchor){
        var panel=MenuAt(anchor);Heading(panel,IlamaLanguage.T("タブグループ"));
        Option(panel,activePage==null?IlamaLanguage.T("＋  グループを作成"):IlamaLanguage.T("＋  このタブで新規作成"),()=>EditGroup(null,activePage),"#FFB3CD");
        foreach(var g in groups)Option(panel,"●  "+g.Name+"   "+pages.Count(x=>x.Group==g),()=>EditGroupMenu(groupMenu,g),GroupColor(g));
        if(groups.Count==0)Heading(panel,IlamaLanguage.T("タブを右クリックして移動できます"));
        if(savedSets.Count>0)Heading(panel,IlamaLanguage.T("このPCに保存済み"));
        foreach(var set in savedSets)Option(panel,IlamaLanguage.T("{0}　{1} 件    ›",set.name,set.links.Length),()=>SavedMenu(set));
    }
    void EditGroupMenu(FrameworkElement anchor,TabGroup g){
        var panel=MenuAt(anchor);Heading(panel,g.Name);
        if(activePage!=null&&activePage.Group!=g)Option(panel,IlamaLanguage.T("現在のタブをここへ移動"),()=>MovePage(activePage,g));
        Option(panel,IlamaLanguage.T("＋  このグループで開く"),()=>NewMenu(groupMenu,g));
        if(pages.Any(p=>p.Group==g)){
            bool update=savedSets.Any(s=>s.name==g.Name);
            Option(panel,update?IlamaLanguage.T("同名の保存内容を更新"):IlamaLanguage.T("このPCにグループを保存"),()=>SaveSet(g),"#8EDFC8");
        }
        Option(panel,IlamaLanguage.T("名前と色を変更"),()=>EditGroup(g,null));
        Option(panel,g.Folded?IlamaLanguage.T("展開する"):IlamaLanguage.T("折りたたむ"),()=>{g.Folded=!g.Folded;PaintTabs();});
        Option(panel,IlamaLanguage.T("グループを解除してタブを残す"),()=>Ungroup(g));
    }
    void Ungroup(TabGroup g){
        foreach(var p in pages.Where(x=>x.Group==g))p.Group=null;
        foreach(var r in recentTabs.Where(x=>x.Group==g))r.Group=null;
        groups.Remove(g);PaintTabs();
    }
    void EditGroup(TabGroup g,PageTab page){
        var panel=MenuAt(groupMenu);Heading(panel,g==null?IlamaLanguage.T("グループを作成"):IlamaLanguage.T("グループを編集"));
        var input=new TextBox{Text=g==null?"":g.Name,MaxLength=24,Background=Ink("#15161E"),Foreground=Brushes.White,
           CaretBrush=Brushes.White,Padding=new Thickness(8),Margin=new Thickness(4),BorderBrush=Ink("#52576A")};
        panel.Children.Add(input);
        var row=new StackPanel{Orientation=Orientation.Horizontal};panel.Children.Add(row);
        int color=g==null?groups.Count%groupColors.Length:g.Color;
        Action repaint=()=>{for(int n=0;n<row.Children.Count;n++)((Button)row.Children[n]).Content=n==color?"◉":"●";};
        for(int i=0;i<groupColors.Length;i++){
            int n=i;
            var b=StripButton("●",()=>{color=n;repaint();},IlamaLanguage.T("色 {0}",i+1));
            b.Foreground=Ink(groupColors[i]);b.FontSize=20;b.Padding=new Thickness(6,2,6,2);row.Children.Add(b);
        }
        repaint();
        var error=new TextBlock{Foreground=Ink("#FFB1BA"),Margin=new Thickness(6,1,6,1),FontSize=12};
        panel.Children.Add(error);
        Action save=()=>{
            var name=input.Text.Trim();
            if(name==""||groups.Any(x=>x!=g&&String.Equals(x.Name,name,StringComparison.OrdinalIgnoreCase))){
                error.Text=name==""?IlamaLanguage.T("グループ名を入力してください"):IlamaLanguage.T("同じ名前のグループがあります");input.Focus();return;
            }
            var target=g??new TabGroup();
            target.Name=name;target.Color=color;
            if(g==null)groups.Add(target);
            fly.IsOpen=false;
            if(page!=null)MovePage(page,target);else PaintTabs();
        };
        var submit=StripButton(g==null?IlamaLanguage.T("作成"):IlamaLanguage.T("保存"),save,IlamaLanguage.T("Enter で確定"),true);panel.Children.Add(submit);
        input.KeyDown+=(s,e)=>{if(e.Key==Key.Enter&&!e.ImeProcessedKey.Equals(Key.Enter)){save();e.Handled=true;}};
        Dispatcher.BeginInvoke(new Action(()=>{input.Focus();input.SelectAll();}));
    }
    // User-initiated bookmarks only. No profile data, sign-in redirects or form state.
    sealed class SavedSet {
        public string name{get;set;}
        public int color{get;set;}
        public string[] links{get;set;}
    }
    string SetsFile {get{return Path.Combine(folder,"tab-groups.json");}}
    readonly List<SavedSet> savedSets=new List<SavedSet>();
    static int LinkKind(string address){
        Uri u;
        if(!WebPage(address,out u)||address.Length>2000)return -1;
        if(Safe(address))return OfficialTab;
        int i=Array.IndexOf(tabHosts,u.Host);
        return i>=0?i:OutsideVideo(address)?4:-1;
    }
    static string Bookmark(string address){
        int kind=LinkKind(address);
        if(kind<0)return "";
        if(kind==4)return address;
        Uri u=new Uri(address);
        if(System.Text.RegularExpressions.Regex.IsMatch(u.AbsolutePath,@"(?i)login|session|register|oauth|auth/|callback|account|password|reset|verify|payment|checkout|confirm|logout"))return "";
        var query=u.Query.TrimStart('?').Split('&').Where(q=>System.Text.RegularExpressions.Regex.IsMatch(q,@"^(?:tags|sort|date|page|keyword|s|query|type|rating|user)=[\w%+.,~-]+$"));
        string args=String.Join("&",query);
        return u.GetLeftPart(UriPartial.Path)+(args==""?"":"?"+args);
    }
    void LoadSets(){
        try{
            if(!File.Exists(SetsFile))return;
            var data=json.Deserialize<SavedSet[]>(File.ReadAllText(SetsFile));
            foreach(var set in data){
                if(set==null||String.IsNullOrWhiteSpace(set.name)||set.name.Length>24||set.color<0||set.links==null)continue;
                set.links=set.links.Where(x=>!String.IsNullOrEmpty(x)&&Bookmark(x)==x).ToArray();
                if(set.links.Length>0)savedSets.Add(set);
            }
        }catch{savedSets.Clear();}
    }
    void StoreSets(List<SavedSet> next){
        try{
            var path=SetsFile+".new";
            File.WriteAllText(path,json.Serialize(next));
            if(File.Exists(SetsFile))File.Replace(path,SetsFile,null);else File.Move(path,SetsFile);
            savedSets.Clear();savedSets.AddRange(next);
        }catch{MessageBox.Show(this,IlamaLanguage.T("グループを保存できませんでした。保存先を確認してください。"),"ILAMA");}
    }
    void SaveSet(TabGroup g){
        var urls=pages.Where(p=>p.Group==g).Select(p=>Bookmark(ReopenAddress(p))).Where(s=>s!="").ToArray();
        if(urls.Length==0){MessageBox.Show(this,IlamaLanguage.T("保存できるタブがありません。"),"ILAMA");return;}
        var next=savedSets.Where(s=>s.name!=g.Name).ToList();
        next.Add(new SavedSet{name=g.Name,color=g.Color,links=urls});
        StoreSets(next);GroupsMenu(groupMenu);
    }
    void RestoreSet(SavedSet set){
        string name=set.name;
        for(int i=2;groups.Any(g=>g.Name==name);i++){
            string suffix=" ("+i+")";
            name=set.name.Substring(0,Math.Min(set.name.Length,24-suffix.Length))+suffix;
        }
        var group=new TabGroup{Name=name,Color=set.color};
        groups.Add(group);
        foreach(var link in set.links)NewPage(LinkKind(link),link,group,null,"",null,true);
        var first=pages.FirstOrDefault(p=>p.Group==group);
        if(first!=null)ActivatePage(first);else Ungroup(group);
    }
    void SavedMenu(SavedSet set){
        var panel=MenuAt(groupMenu);
        Heading(panel,IlamaLanguage.T("{0}　{1} タブ",set.name,set.links.Length));
        Option(panel,IlamaLanguage.T("新しいグループとして開く"),()=>RestoreSet(set));
        Option(panel,IlamaLanguage.T("保存したグループを削除"),()=>{
            if(MessageBox.Show(this,IlamaLanguage.T("「{0}」の保存を削除しますか？ 開いているタブは残ります。",set.name),"ILAMA",MessageBoxButton.YesNo)==MessageBoxResult.Yes)
                StoreSets(savedSets.Where(s=>s!=set).ToList());
        },"#FFB3CD");
    }
    void AllMenu(){
        var panel=MenuAt(tabMenu);
        var stash=Option(panel,IlamaLanguage.T("まとめたタブの履歴を開く"),ShowTabStash,"#FFB3CD");
        var named=Option(panel,IlamaLanguage.T("名前付きグループ"),()=>GroupsMenu(groupMenu));
        var diagnostic=Option(panel,IlamaLanguage.T("ブラウザ診断"),ShowBrowserReport,"#8EDFC8");
        Button undo=recentTabs.Count>0?Option(panel,IlamaLanguage.T("↶  閉じたタブを開く   Ctrl+Shift+T"),Reopen,"#FFB3CD"):null;
        var filter=new TextBox{Background=Ink("#15161E"),Foreground=Brushes.White,CaretBrush=Brushes.White,
            Padding=new Thickness(8),Margin=new Thickness(4),BorderBrush=Ink("#52576A")};
        Heading(panel,IlamaLanguage.T("タブ検索　・　タイトル / グループ / サイト"));
        panel.Children.Add(filter);
        var entries=new Dictionary<Button,string>();
        foreach(var page in OrderedPages()){var button=Option(panel,(activePage==page?"✓  ":"")+(page.Group==null?"":page.Group.Name+"  /  ")+page.Label,()=>ActivatePage(page),page.Group==null?"#DFE2EE":GroupColor(page.Group));
            entries[button]=((TextBlock)button.Content).Text+" "+new Uri(page.Address).Host;
        }
        var empty=new TextBlock{Text=IlamaLanguage.T("一致するタブはありません"),Margin=new Thickness(10),Foreground=Ink("#C2C7D8")};
        panel.Children.Add(empty);ShowPart(empty,false);
        filter.TextChanged+=(s,e)=>{
            ShowPart(stash,filter.Text.Trim()=="");ShowPart(named,filter.Text.Trim()=="");
            ShowPart(diagnostic,filter.Text.Trim()=="");
            if(undo!=null)ShowPart(undo,filter.Text.Trim()=="");
            foreach(var item in entries)ShowPart(item.Key,item.Value.IndexOf(filter.Text.Trim(),StringComparison.OrdinalIgnoreCase)>=0);
            ShowPart(empty,!entries.Keys.Any(x=>x.Visibility==Visibility.Visible));
        };
        filter.KeyDown+=(s,e)=>{if(e.Key==Key.Enter){
            var first=entries.Keys.FirstOrDefault(x=>x.IsVisible);
            if(first!=null){e.Handled=true;first.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}
        }};
        Dispatcher.BeginInvoke(new Action(()=>filter.Focus()));
    }
    string ReopenAddress(PageTab p){
        if(p.Kind==4||p.Ready==null||!p.Ready.IsCompleted)return p.Address;
        var w=p.View.CoreWebView2;
        var u=w==null?p.Address:w.Source;
        Uri parsed;
        if(!WebPage(u,out parsed))return p.Address;
        if(p.Kind==OfficialTab)return Safe(u)&&!System.Text.RegularExpressions.Regex.IsMatch(parsed.AbsolutePath,@"(?i)login|oauth|auth/|callback|reset|account")?u:root;
        return parsed.Host==tabHosts[p.Kind]?u:TabRoot(p.Kind);
    }
    void Duplicate(PageTab p){
        NewPage(p.Kind,Bookmark(ReopenAddress(p)),p.Group,p.Parent,p.Article);
    }
    void Reopen(){
        if(recentTabs.Count==0)return;
        int i=recentTabs.Count-1;
        var record=recentTabs[i];recentTabs.RemoveAt(i);
        int previous=pages.Count;
        NewPage(record.Kind,record.Address,record.Group,null,"",null,true);
        if(pages.Count==previous)return;
        var restored=pages.Last();
        pages.Remove(restored);pages.Insert(Math.Min(record.Index,pages.Count),restored);
        ActivatePage(restored);
    }
    void ReleaseView(WebView2CompositionControl v){
        if(v==null)return;
        if(v.CoreWebView2!=null)fallbackViews.Remove(v.CoreWebView2);
        var parent=v.Parent as Panel;if(parent!=null)parent.Children.Remove(v);
        v.Dispose();
    }
    void ClosePage(PageTab p){ClosePageCore(p,true,true);}
    // Stashing is a transfer to a durable list, not a recent-close action.
    // Suppress intermediate activation after bulk close and rollback.
    void ClosePageForStash(PageTab p){CancelPendingTransferForStash(p);ClosePageCore(p,false,false);}
    void ClosePageCore(PageTab p,bool recordRecent,bool activateNext){
        if(!pages.Contains(p))return;
        var order=OrderedPages().ToList();int index=order.IndexOf(p);
        var address=recordRecent?Bookmark(ReopenAddress(p)):"";
        if(!String.IsNullOrEmpty(address)){
            recentTabs.Add(new ClosedTab{Index=pages.IndexOf(p),Kind=p.Kind,Address=address,Group=p.Group});
            if(recentTabs.Count>16)recentTabs.RemoveAt(0);
        }
        bool selected=p==activePage;
        if(selected)ShowSite(false);
        pages.Remove(p);order.Remove(p);
        foreach(var child in pages.Where(x=>x.Parent==p)){
            child.Parent=null;
            if(child==activePage){
                returnIndex=-1;ShowPart(tabReturn,false);ShowPart(playerArticle,false);
                if(tabIndex==4)TabHint(tabInfo.Text);else HistoryState();
            }
        }
        if(p.Kind<OfficialTab&&readers[p.Kind]==p.View){
            var other=pages.LastOrDefault(t=>t.Kind==p.Kind);
            readers[p.Kind]=other==null?null:other.View;
            creating[p.Kind]=other==null?null:other.Ready;
        }
        if(p.View==primarySite){
            site=primarySite=idlePlayer;lastVideo="";lastProgress="";playerSecond=playerDuration=0;
        }
        if(p.View==idlePlayer){
            if(idlePlayer.CoreWebView2!=null){
                idlePlayer.CoreWebView2.IsMuted=true;
                idlePlayer.CoreWebView2.Stop();
                idlePlayer.CoreWebView2.Navigate("about:blank");
            }
        }else ReleaseView(p.View);
        if(p.EagerHost!=null){
            var hostParent=p.EagerHost.Parent as Panel;
            if(hostParent!=null)hostParent.Children.Remove(p.EagerHost);
            p.EagerHost=null;
        }
        if(selected&&activateNext&&order.Count>0)ActivatePage(p.Parent!=null&&pages.Contains(p.Parent)?p.Parent:order[Math.Min(index,order.Count-1)]);
        else PaintTabs();
    }
    void ObservePage(PageTab p){
        var w=p.View.CoreWebView2;
        TrackTabStashNavigation(p,w);
        Action title=()=>{
            if(closed||!pages.Contains(p))return;
            string t=(w.DocumentTitle??"").Trim();
            if(t.Length>0&&t!="about:blank"&&!t.StartsWith("https://")){
                p.Title=t.Length>125?t.Substring(0,125):t;
                BindCaption(p);
            }
        };
        ulong backgroundNavigation=0;
        w.NavigationStarting+=(s,e)=>{if(p.BackgroundOpen)backgroundNavigation=e.NavigationId;};
        if(p.Kind==OfficialTab){
            w.NavigationStarting+=(s,e)=>{
                if(!pages.Contains(p))return;
                RecordRoute(p,e.IsRedirected?Intent.Redirect:Intent.None,e.Cancel?Place.Denied:Place.Browse,WebAddress(e.Uri));
            };
            w.NavigationCompleted+=(s,e)=>{if(pages.Contains(p))RecordResult(p,e.IsSuccess&&e.HttpStatusCode<400,e.HttpStatusCode);};
        }
        w.DocumentTitleChanged+=(s,e)=>title();
        w.NavigationCompleted+=(s,e)=>{
            title();
            if(!closed&&pages.Contains(p)&&activePage!=p){
                w.IsMuted=true;PauseHidden(w);
                if(p.BackgroundOpen&&e.NavigationId==backgroundNavigation){
                    p.BackgroundError=!e.IsSuccess||e.HttpStatusCode>=400;
                    if(p.BackgroundError)p.BackgroundNavigationRequested=false;
                    BindCaption(p);
                    // The eager renderer needs a real visible viewport while
                    // loading. After idle time, stop rendering it; suspend only
                    // lists, never player/login/download pages.
                    IdleList(p,true);
                }
            }
        };
        title();
    }
    async void PauseHidden(CoreWebView2 w){
        try{await w.ExecuteScriptAsync("document.querySelectorAll('video,audio').forEach(v=>v.pause())");}catch{}
    }
    // Suspend inactive lists only, keeping the document and navigation stack.
    // Newly eager tabs get a visible (non-presented) renderer during initial
    // loading. Cool them down after the same idle period, without ever
    // suspending player/login/download pages.
    async void IdleList(PageTab p,bool eager=false){
        int version=++p.IdleVersion;
        await Task.Delay(90000);
        if(closed||p.IdleVersion!=version||activePage==p||!pages.Contains(p))return;
        try{
            if(eager){
                if(!p.BackgroundOpen||p.EagerHost==null)return;
                ShowPart(p.View,false);
                if(p.Kind>=4)return;
            }
            var w=p.View.CoreWebView2;
            if(w!=null&&await w.TrySuspendAsync()&&!closed&&activePage==p)w.Resume();
        }catch{}
    }
    // As with the 16.6 background readers, preserve a measurable, visible
    // WebView2 surface inside the clipped content viewport. Opacity is visual
    // isolation; input, keyboard traversal and z-order are isolated separately.
    // The wrapper stays the tab's parent for its entire life, including when
    // the user selects it before initialization has completed.
    void PresentEagerPage(PageTab p,bool presented,bool keepLoaded=false){
        var host=p.EagerHost;
        if(host==null){ShowPart(p.View,presented);return;}
        if(presented){
            host.Opacity=1;host.IsHitTestVisible=true;
            Panel.SetZIndex(host,0);
            host.ClearValue(KeyboardNavigation.TabNavigationProperty);
            p.View.ClearValue(FocusableProperty);
            p.View.ClearValue(IsHitTestVisibleProperty);
            ShowPart(p.View,true);
        }else{
            host.Opacity=0;host.IsHitTestVisible=false;
            Panel.SetZIndex(host,-5);
            KeyboardNavigation.SetTabNavigation(host,KeyboardNavigationMode.None);
            p.View.Focusable=false;p.View.IsHitTestVisible=false;
            ShowPart(p.View,keepLoaded);
        }
    }
    void ParkPage(){
        var p=activePage;
        if(p!=null){
            if(p.Kind<4&&resolving&&ArticleUrl(p.Kind,jumpUrl))p.Pending=jumpUrl;
            if(p.Kind==3&&!resolving&&p.Nav.Jump==CurrentArticle())p.Nav.Jump="";
            if(p.Kind==4)p.Nav.PendingAge=false;
            if(p.Kind==OfficialTab){
                p.Queue=queue;p.Second=playerSecond;p.Duration=playerDuration;
            }
            var w=p.View.CoreWebView2;
            if(w!=null){
                w.IsMuted=true;
                if(p.Kind==4)PauseExternal(w);else if(p.Kind==OfficialTab)PauseHidden(w);
            }
            PresentEagerPage(p,false);
            if(p.Kind<4&&w!=null&&!p.BackgroundOpen)IdleList(p);
        }
        LeaveTabs();
        activePage=null;
        returnIndex=-1;
        priorityKey="";videoPriority=DateTime.MinValue;queuedPlay=false;
        ShowPart(site,false);ShowPart(bar,false);tick.Stop();
    }
    void ShowSite(bool yes,bool defaultPage=true){
        if(IlamaLanguage.Isolated&&yes)return;
        if(yes){
            var existing=pages.Where(x=>x.Kind==OfficialTab).OrderByDescending(x=>x.LastActive).FirstOrDefault();
            if(existing!=null)ActivatePage(existing);else NewPage(OfficialTab,root+"favorites/videos",null);
            return;
        }
        EndCinema();CloseLinks();FullScreen(false);
        ParkPage();
        queue=null;UpdateQueue("");
        ShowPart(home,true);home.Focus();PaintTabs();
    }
    void Navigate(string url){
        if(IlamaLanguage.Isolated)return;
        if(!Safe(url))return;
        if(activePage==null||activePage.Kind!=OfficialTab){
            var list=activePage==null?queue:null;
            var origin=activePage!=null&&activePage.Kind<4?activePage:null;
            var match=pages.FirstOrDefault(x=>x.Kind==OfficialTab&&x.View.Source!=null&&x.View.Source.AbsoluteUri==url);
            if(match!=null&&origin==null){if(list!=null)match.Queue=list;ActivatePage(match);return;}
            NewPage(OfficialTab,url,origin==null?null:origin.Group,origin,jumpUrl,list);
            return;
        }
        Prioritize(KeyOf(url));
        if(site.Source==null||(site.Source.AbsoluteUri.TrimEnd('/')!=url.TrimEnd('/')&&
           (KeyOf(url)==""||KeyOf(url)!=KeyOf(site.Source.AbsoluteUri))))site.Source=new Uri(url);
        site.Focus();
    }
    void OpenTab(int i,string url=null,bool reload=false,bool original=false){
        if(IlamaLanguage.Isolated)return;
        if(i<0||i>4||original&&!ArticleUrl(i,url))return;
        var parent=activePage==null?null:activePage.Parent;
        PageTab p;
        if(i==4){
            if(url==null)url=watchUrl;
            if(!OutsideVideo(url))return;
            p=activePage!=null&&activePage.Kind==4&&activePage.Address==url?activePage:null;
            if(p==null){
                var origin=activePage!=null&&activePage.Kind<4?activePage:null;
                NewPage(4,url,origin==null?null:origin.Group,origin,origin==null?"":jumpUrl);return;
            }
        }else{
            p=activePage!=null&&activePage.Kind==i?activePage:
                parent!=null&&parent.Kind==i&&pages.Contains(parent)?parent:pages.Where(x=>x.Kind==i).OrderByDescending(x=>x.LastActive).FirstOrDefault();
            if(p==null){NewPage(i,url??TabRoot(i),null);return;}
        }
        ActivatePage(p,url,reload,original);
    }
    PageTab NewPage(int kind,string url,TabGroup group,PageTab parent=null,string article="",PlaylistQueue list=null,bool lazy=false,bool background=false){
        bool fixture=kind==OfficialTab&&((NewTabFocusFixtureRequested&&IsNewTabFocusFixtureAddress(url))||
            (TabStashFixtureRequested&&IsTabStashFixtureAddress(url)));
        if(closed||IlamaLanguage.Isolated&&!fixture)return null;
        if(fixture&&ShouldFailTabStashFixtureCreate(url,lazy))return null;
        Uri u;
        if(kind<0||kind>OfficialTab||!WebPage(url,out u))return null;
        if(!fixture&&(kind<4?u.Host!=tabHosts[kind]:kind==4?!OutsideVideo(url):!Safe(url)))return null;
        // Only the normal player and ordinary directory-list popup router call
        // the eager background path. Other new-tab / service flows stay unchanged.
        if(background&&!fixture&&(kind==4||kind<4&&DetailPath(kind,u)))return null;
        var p=new PageTab{Sequence=++pageNumber,Kind=kind,Address=url,Group=group,Parent=parent,Article=article,Queue=list,BackgroundOpen=background};
        if(kind==OfficialTab&&firstPlayer&&!background){
            firstPlayer=false;p.View=idlePlayer;
            if(lazy)ShowPart(p.View,false);
            pages.Add(p);
            if(!fixture){p.Ready=Task.FromResult(true);ObservePage(p);}
        }else{
            p.View=new WebView2CompositionControl{DefaultBackgroundColor=System.Drawing.Color.FromArgb(255,19,20,26)};
            pages.Add(p);
            if(background){
                // WebView2CompositionControl does not reliably initialize from
                // a collapsed tree. Give it the real content size, but keep the
                // whole wrapper invisible and input-inert before attachment.
                // Do not put eager readers under tabSurface: it is collapsed
                // whenever the selected page is not a reader.
                p.EagerHost=new Grid{ClipToBounds=true,Focusable=false};
                PresentEagerPage(p,false,true);
                p.EagerHost.Children.Add(p.View);
                var viewport=(Grid)idlePlayer.Parent;
                viewport.Children.Insert(viewport.Children.IndexOf(tabSurface),p.EagerHost);
            }else{
                if(lazy)ShowPart(p.View,false);
                if(kind==OfficialTab){
                    var host=(Grid)idlePlayer.Parent;host.Children.Insert(host.Children.IndexOf(idlePlayer),p.View);
                }else tabSurface.Children.Add(p.View);
            }
        }
        if(kind<4&&DetailPath(kind,u)){
            string detailUrl=u.GetLeftPart(UriPartial.Path);
            if(ArticleUrl(kind,detailUrl)){
                p.InitialArticle=detailUrl;
                if(MarkedArticle(kind,url)!="")p.Pending=p.Address=detailUrl;
            }
        }
        if(background){
            PaintTabsWithoutReveal();
            var ready=LoadBackgroundPage(p,p.Ready);
            p.Ready=ready;
            ObserveBackgroundLoad(p,ready);
        }else if(!lazy)ActivatePage(p);
        return p;
    }
    async Task LoadBackgroundPage(PageTab p,Task ready){
        if(ready==null)await InitPage(p);else await ready;
        if(closed||!pages.Contains(p))return;
        var w=p.View.CoreWebView2;
        w.IsMuted=true;
        if(!NewTabFocusFixtureRequested&&!TabStashFixtureRequested)await SetPageTheme(w,p.Kind==OfficialTab?"iwara.tv":tabHosts[p.Kind]);
        if(closed||!pages.Contains(p))return;
        // ActivatePage awaits the same task. A fast manual selection therefore
        // cannot issue a second initial navigation or steal another tab's view.
        p.BackgroundNavigationRequested=true;
        try{w.Navigate(p.Address);}catch{p.BackgroundNavigationRequested=false;throw;}
    }
    async void ObserveBackgroundLoad(PageTab p,Task ready){
        try{await ready;}
        catch{
            if(closed||!pages.Contains(p)||p.Ready!=ready||activePage==p)return;
            p.Ready=null;p.BackgroundError=true;p.BackgroundNavigationRequested=false;
            // A failed initialization should not keep a blank renderer hot.
            PresentEagerPage(p,false);
            BindCaption(p);
        }
    }
    async Task InitPage(PageTab p){
        if(TabStashFixtureRequested&&IsTabStashFixtureAddress(p.Address))await InitTabStashFixturePage(p);
        else if(NewTabFocusFixtureRequested&&IsNewTabFocusFixtureAddress(p.Address))await InitNewTabFocusFixturePage(p);
        else if(p.Kind==OfficialTab){
            var env=home.CoreWebView2.Environment;
            await p.View.EnsureCoreWebView2Async(env);
            if(closed||!pages.Contains(p))return;
            await PreparePlayer(p.View.CoreWebView2,env);
        }else await CreateReader(p);
        if(!closed&&pages.Contains(p))ObservePage(p);
    }
    async void ActivatePage(PageTab p,string url=null,bool reload=false,bool original=false){
        bool fixture=p!=null&&p.Kind==OfficialTab&&((NewTabFocusFixtureRequested&&IsNewTabFocusFixtureAddress(p.Address))||
            (TabStashFixtureRequested&&IsTabStashFixtureAddress(p.Address)));
        if(IlamaLanguage.Isolated&&!fixture){if(TabDesignFixtureRequested)ActivateTabDesignFixture(p);return;}
        if(fixture&&(url!=null&&!IsNewTabFocusFixtureAddress(url)&&!IsTabStashFixtureAddress(url)||original))return;
        if(closed||!pages.Contains(p))return;
        if(p==activePage&&p.Ready!=null&&!p.Ready.IsFaulted&&!reload&&url==null){
            if(p.Group!=null)p.Group.Folded=false;
            PaintTabs();p.View.Focus();return;
        }
        if(p.Group!=null)p.Group.Folded=false;
        EndCinema();CloseLinks();FullScreen(false);
        ParkPage();activePage=p;p.IdleVersion++;p.LastActive=++tabSequence;
        // Once explicitly selected, this tab follows ordinary park/resume
        // semantics. Keep the initial-navigation flag until the shared Ready
        // task completes, to prevent duplicate navigation.
        p.BackgroundOpen=false;
        int ticket=tabTicket,i=p.Kind;
        ShowPart(home,false);
        returnIndex=p.Parent!=null?p.Parent.Kind:-1;
        if(i==OfficialTab){
            primarySite=site=p.View;
            last=lastProgress=lastVideo="";resumeAt=0;ResetLinks();
            playerSecond=p.Second;playerDuration=p.Duration;
            queue=p.Queue;
            ShowPart(bar,true);ControlsForVideo(false);
            if(returnIndex>=0&&returnIndex<4){
                tabReturn.Content=IlamaLanguage.T("掲載元へ");tabReturn.ToolTip=tabNames[returnIndex];ShowPart(tabReturn,true);
            }
            status.Text=IlamaLanguage.T("読み込み中…");
        }else{
            queue=null;UpdateQueue("");tabIndex=i;readers[i]=p.View;
            if(i<4)returnIndex=i;
            else{
                ShowPart(frameToggle,hostedPlayer!=null&&hostedPlayer.IsDestroyed()==0);
            }
            ShowPart(tabBar,true);ShowPart(tabSurface,true);
            ShadeLabel(readerDark,ReaderHost());TabHint(IlamaLanguage.T("開いています…"));
        }
        PresentEagerPage(p,true);PaintTabs();HistoryState();
        try{
            if(p.Ready==null)p.Ready=InitPage(p);
            if(i!=OfficialTab)creating[i]=p.Ready;
            await p.Ready;
            if(closed||ticket!=tabTicket||activePage!=p)return;
            var w=p.View.CoreWebView2;
            HistoryState();
            if(i<4&&w.IsSuspended)w.Resume();
            if(!fixture)await SetPageTheme(w,i==OfficialTab?"iwara.tv":ReaderHost());
            if(closed||ticket!=tabTicket||activePage!=p)return;
            bool failedBackground=p.BackgroundError;
            bool alreadyRequested=p.BackgroundNavigationRequested&&!failedBackground;
            p.BackgroundOpen=p.BackgroundNavigationRequested=p.BackgroundError=false;
            BindCaption(p);
            w.IsMuted=p.Muted||i<4;
            if(i==OfficialTab){
                var address=p.View.Source==null?p.Address:p.View.Source.AbsoluteUri;
                BeginStartup(address,true);
                ShowPart(playerArticle,sourceVideo!=""&&sourceVideo==KeyOf(address)&&ArticleUrl(returnIndex,sourceArticle));
                if(!fixture)tick.Start();
            }
            // Explicit destinations supersede suspended lookups. A new tab has
            // no history, so retain the plain article as its return destination.
            bool blank=String.IsNullOrEmpty(w.Source)||w.Source=="about:blank";
            string lookup=url==null?p.Pending:MarkedArticle(i,url);
            p.Pending="";
            if(original){jumpUrl=url;OpenArticle();}
            else if(lookup!=""){
                if(blank)p.InitialArticle=lookup;
                ResolveTile(lookup);
            }else if(url!=null)w.Navigate(url);
            else if(blank&&p.InitialArticle!=""){jumpUrl=p.InitialArticle;OpenArticle();}
            else if(blank){if(!alreadyRequested)w.Navigate(p.Address);}
            else if(reload)w.Reload();
            else if(failedBackground){
                if(i==OfficialTab)status.Text=BackgroundTabRetryText();
                else TabHint(BackgroundTabRetryText());
            }
            else if(i<4)TabHint(ReadyHint(i,w.Source));
            else if(i==4){
                ShowLocation(p,w,true);
                WorkReady(p,w,true);
            }
            p.View.Focus();
        }catch(Exception){
            if(p.Ready!=null&&p.Ready.IsFaulted)p.Ready=null;
            if(!closed&&activePage==p){
                if(i==OfficialTab)status.Text=IlamaLanguage.T("タブを開けませんでした。再度選択してください");
                else TabHint(IlamaLanguage.T("タブを開けませんでした。再度選択してください"));
            }
        }
    }
    bool CurrentReader(int i,WebView2CompositionControl view){return !closed&&tabIndex==i&&readers[i]==view;}
    void DisposeTabs(){
        foreach(var p in pages)if(p.View!=idlePlayer)p.View.Dispose();
        pages.Clear();idlePlayer.Dispose();
    }
}
