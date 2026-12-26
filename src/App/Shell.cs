using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Wpf;

partial class Luma : Window {
    [STAThread] static void Main(){
        RunDesktop();
    }
    readonly WebView2CompositionControl feed=new WebView2CompositionControl();
    readonly WebView2CompositionControl home=new WebView2CompositionControl();
    WebView2CompositionControl primarySite;
    WebView2CompositionControl site;
    readonly DispatcherTimer tick=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(950)};
    readonly Grid views=new Grid();
    // Browser chrome owns an opaque, independently measured top band.
    // Chromium descendants can only occupy the clipped content viewport.
    readonly StackPanel chromeHost=new StackPanel{Background=Ink("#13141A"),ClipToBounds=true};
    readonly Grid backgroundReaders=new Grid{ClipToBounds=true,Opacity=0,Focusable=false,IsHitTestVisible=false};
    readonly StackPanel bar=new StackPanel();
    readonly StackPanel splash=new StackPanel{
        VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
    readonly WrapPanel actions=new WrapPanel();
    readonly TextBlock status=new TextBlock{Margin=new Thickness(10,6,8,5),TextTrimming=TextTrimming.CharacterEllipsis};
    readonly TextBlock metric=new TextBlock{Margin=new Thickness(10,6,10,5)};
    Button preload,toggle,resume;
    bool fullScreen;
    WindowState savedState;
    Rect savedBounds;
    static SolidColorBrush Ink(string value){return new SolidColorBrush((Color)ColorConverter.ConvertFromString(value));}
    static void ShowPart(UIElement part,bool show){part.Visibility=show?Visibility.Visible:Visibility.Collapsed;}
    void FullScreen(bool on){
        if(fullScreen==on)return;
        fullScreen=on;PaintTabs();
        FloatControls(on&&screen!=null);
        if(on){
            savedState=WindowState;
            savedBounds=RestoreBounds;
            ShowPart(bar,false);ShowPart(tabBar,false);
            WindowState=WindowState.Normal;
            WindowStyle=WindowStyle.None;
            ResizeMode=ResizeMode.NoResize;
            WindowState=WindowState.Maximized;
        }else{
            WindowState=WindowState.Normal;
            ResizeMode=ResizeMode.CanResize;
            WindowStyle=WindowStyle.SingleBorderWindow;
            if(!savedBounds.IsEmpty){
                Left=savedBounds.X;Top=savedBounds.Y;Width=savedBounds.Width;Height=savedBounds.Height;
            }
            WindowState=savedState;
            ApplyWindowTheme();
            ShowPart(bar,site.IsVisible&&screen==null);ShowPart(tabBar,tabSurface.IsVisible);
        }
    }
    Button Btn(string name,Action run,bool accent=false){
        var b=new Button{Content=name,Padding=new Thickness(11,7,11,7),Margin=new Thickness(3),
            Background=Ink(accent?"#FFABC0":"#242630"),Foreground=accent?Brushes.Black:Brushes.White,
            BorderThickness=new Thickness(0),Cursor=Cursors.Hand};
        var template=new ControlTemplate(typeof(Button));
        var body=new FrameworkElementFactory(typeof(Border));
        body.Name="Surface";
        body.SetValue(Border.CornerRadiusProperty,new CornerRadius(7));
        body.SetValue(Border.BackgroundProperty,new TemplateBindingExtension(Button.BackgroundProperty));
        body.SetValue(Border.PaddingProperty,new TemplateBindingExtension(Button.PaddingProperty));
        var content=new FrameworkElementFactory(typeof(ContentPresenter));
        content.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Center);
        content.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
        body.AppendChild(content);
        template.VisualTree=body;
        var hover=new Trigger{Property=IsMouseOverProperty,Value=true};
        hover.Setters.Add(new Setter(Border.BackgroundProperty,Ink(accent?"#FFC1D1":"#383B4B"),"Surface"));
        template.Triggers.Add(hover);
        var down=new Trigger{Property=Button.IsPressedProperty,Value=true};
        down.Setters.Add(new Setter(Border.BackgroundProperty,Ink(accent?"#F08AA9":"#50546B"),"Surface"));
        template.Triggers.Add(down);
        var disabled=new Trigger{Property=IsEnabledProperty,Value=false};
        disabled.Setters.Add(new Setter(OpacityProperty,.43));template.Triggers.Add(disabled);
        b.Template=template;
        b.Click+=(s,e)=>run();
        actions.Children.Add(b);
        return b;
    }
    // Background readers stay loaded at the content size, but never paint
    // or handle input and are not siblings underneath the native toolbar.
    void AttachBackgroundReader(WebView2CompositionControl view){
        if(view==null)throw new ArgumentNullException("view");
        if(view.Parent==backgroundReaders)return;
        if(view.Parent!=null)throw new InvalidOperationException("Background reader already has a parent.");
        view.Focusable=false;view.IsHitTestVisible=false;
        backgroundReaders.Children.Add(view);
    }
    void DetachBackgroundReader(WebView2CompositionControl view){
        if(view!=null&&view.Parent==backgroundReaders)backgroundReaders.Children.Remove(view);
    }
    void BuildShell(){
        Title="ILAMA";
        UseLayoutRounding=true;
        var tooltip=new Style(typeof(ToolTip));
        tooltip.Setters.Add(new Setter(Control.BackgroundProperty,Ink("#282A37")));
        tooltip.Setters.Add(new Setter(Control.ForegroundProperty,Ink("#F1F2FB")));
        tooltip.Setters.Add(new Setter(Control.BorderBrushProperty,Ink("#4D5065")));
        tooltip.Setters.Add(new Setter(Control.PaddingProperty,new Thickness(10,6,10,6)));
        tooltip.Setters.Add(new Setter(Control.FontSizeProperty,13.0));
        tooltip.Setters.Add(new Setter(FrameworkElement.MaxWidthProperty,490.0));
        Resources[typeof(ToolTip)]=tooltip;
        SourceInitialized+=(sender,e)=>ApplyWindowTheme();
        foreach(var browser in new[]{home,site,feed,searchView,transfer}){
            browser.DefaultBackgroundColor=System.Drawing.Color.FromArgb(255,19,20,26);
            browser.CoreWebView2InitializationCompleted+=(sender,e)=>{
                if(e.IsSuccess&&browser==home)browser.CoreWebView2.Profile.PreferredColorScheme=Microsoft.Web.WebView2.Core.CoreWebView2PreferredColorScheme.Dark;
            };
        }
        Icon=System.Windows.Media.Imaging.BitmapFrame.Create(
            new Uri(System.IO.Path.Combine(assets,"ilama.ico")));
        splash.Children.Add(new Image{Width=84,Height=84,Source=new System.Windows.Media.Imaging.BitmapImage(
            new Uri(System.IO.Path.Combine(assets,"ilama.png")))});
        splash.Children.Add(new TextBlock{Text="ILAMA",FontWeight=FontWeights.Bold,FontSize=28,
            TextAlignment=TextAlignment.Center,Margin=new Thickness(0,10,0,5)});
        splash.Children.Add(new TextBlock{Text=IlamaLanguage.T("ライブラリを開いています…"),FontSize=13,
            TextAlignment=TextAlignment.Center,Foreground=Ink("#C9C5DE")});
        Width=1330;Height=880;MinWidth=840;MinHeight=540;
        WindowStartupLocation=WindowStartupLocation.CenterScreen;
        Background=Ink("#13141A");Foreground=Brushes.White;
        Language=System.Windows.Markup.XmlLanguage.GetLanguage(IlamaLanguage.Current);
        FontFamily=new FontFamily(IlamaLanguage.Current=="zh-Hans"?"Microsoft YaHei UI":IlamaLanguage.Current=="zh-Hant"?"Microsoft JhengHei UI":IlamaLanguage.Current=="ko"?"Malgun Gothic":IlamaLanguage.Current=="en"?"Segoe UI":"Yu Gothic UI");FontSize=14;
        rootView.Background=Ink("#13141A");rootView.ClipToBounds=true;
        frame.Background=Ink("#13141A");frame.ClipToBounds=true;
        Content=rootView;rootView.Children.Add(frame);
        DockPanel.SetDock(chromeHost,Dock.Top);Panel.SetZIndex(chromeHost,10);
        frame.Children.Add(chromeHost);
        BuildTabDeck();
        bar.Margin=new Thickness(10,7,10,4);
        bar.Children.Add(actions);
        var info=new DockPanel();
        metric.Foreground=Ink("#86DEC9");
        DockPanel.SetDock(metric,Dock.Right);
        info.Children.Add(metric);info.Children.Add(status);
        bar.Children.Add(info);chromeHost.Children.Add(bar);
        BuildDirectoryBar();PrepareLinks(frame);InstallCinema(frame);

        views.Background=Ink("#13141A");
        var clipped=new Grid{ClipToBounds=true};
        frame.Children.Add(clipped);
        var viewport=new Grid{ClipToBounds=true};
        clipped.Children.Add(views);views.Children.Add(viewport);
        Panel.SetZIndex(backgroundReaders,-10);
        KeyboardNavigation.SetTabNavigation(backgroundReaders,KeyboardNavigationMode.None);
        viewport.Children.Add(backgroundReaders);
        Panel.SetZIndex(transport,5);
        viewport.Children.Add(searchView);ShowPart(searchView,false);viewport.Children.Add(transfer);ShowPart(transfer,false);viewport.Children.Add(feed);viewport.Children.Add(home);viewport.Children.Add(site);viewport.Children.Add(tabSurface);ShowPart(tabSurface,false);viewport.Children.Add(splash);
        ShowPart(bar,false);ShowPart(site,false);ShowPart(feed,false);
        Closed+=(s,e)=>{tick.Stop();DisposeTray();DisposeTabs();transfer.Dispose();searchView.Dispose();feed.Dispose();home.Dispose();};
    }
}
