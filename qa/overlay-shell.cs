using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// Layout-only probe: no window is shown, no WebView is initialized, no page is
// navigated. Use a fresh isolated profile and a solid fake background surface
// (lime pixels stand in for a provider's header). The actual app's controls,
// layout templates, fonts and dock structure are instantiated via reflection.
internal static class OverlayShellProbe {
    static readonly BindingFlags fields=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    static T Get<T>(object obj,string name) where T:class {
        var f=obj.GetType().GetField(name,fields);
        return f==null?null:f.GetValue(obj) as T;
    }
    static void Layout(FrameworkElement root,int w,int h){
        root.Measure(new Size(w,h));
        root.Arrange(new Rect(0,0,w,h));
        root.UpdateLayout();
    }
    static double Bottom(FrameworkElement child,FrameworkElement root){
        return child.TranslatePoint(new Point(0,child.ActualHeight),root).Y;
    }
    static double Top(FrameworkElement child,FrameworkElement root){
        return child.TranslatePoint(new Point(0,0),root).Y;
    }
    static byte[] RenderBand(FrameworkElement root,int w,int h,int topHeight){
        var bmp=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
        bmp.Render(root);
        int stride=w*4,rows=Math.Max(0,Math.Min(h,topHeight));
        var data=new byte[stride*rows];
        bmp.CopyPixels(new Int32Rect(0,0,w,rows),data,stride,0);
        return data;
    }
    static int SentinelCount(byte[] data){
        int hits=0;
        for(int p=0;p<data.Length;p+=4)
            if(data[p]==0&&data[p+1]==255&&data[p+2]==0&&data[p+3]==255)hits++;
        return hits;
    }
    static int PixelDifference(byte[] a,byte[] b){
        if(a.Length!=b.Length)throw new InvalidOperationException("Band dimensions changed.");
        int changed=0;
        for(int p=0;p<a.Length;p+=4)
            if(a[p]!=b[p]||a[p+1]!=b[p+1]||a[p+2]!=b[p+2]||a[p+3]!=b[p+3])changed++;
        return changed;
    }
    static Border Marker(){return new Border{Background=Brushes.Lime,IsHitTestVisible=false,Focusable=false};}
    [STAThread] static int Main(string[] args){
        try{
            string appPath=args.Single(a=>a.StartsWith("--app=",StringComparison.Ordinal)).Substring(6);
            bool expectBleed=args.Contains("--expect-bleed");
            if(!args.Any(a=>a.StartsWith("--i18n-test=",StringComparison.Ordinal)))
                throw new ArgumentException("An isolated i18n test path is required.");
            var asm=Assembly.LoadFrom(appPath);
            var window=(Window)Activator.CreateInstance(asm.GetType("Luma",true),true);
            var root=Get<Grid>(window,"rootView");
            var frame=Get<DockPanel>(window,"frame");
            var deck=Get<DockPanel>(window,"tabDeck");
            var player=Get<StackPanel>(window,"bar");
            var reader=Get<StackPanel>(window,"tabBar");
            if(root==null||frame==null||deck==null||player==null||reader==null)
                throw new InvalidOperationException("Missing expected app layout.");
            var chrome=Get<StackPanel>(window,"chromeHost");
            var background=Get<Grid>(window,"backgroundReaders");
            // Detach the content; never show the Window or raise its Loaded handlers.
            window.Content=null;
            deck.Visibility=Visibility.Visible;
            player.Visibility=Visibility.Visible;
            reader.Visibility=Visibility.Collapsed;
            // Simulate ordinary video controls: no media requests or real playback.
            foreach(var name in new[]{"prevList","nextList","preload","toggle","resume","enhance","saveVideo","links"})
            {
                var b=Get<Button>(window,name);
                if(b!=null)b.Visibility=Visibility.Visible;
            }
            var marker=Marker();
            root.Children.Insert(0,marker);
            int totalHits=0;int cases=0;
            foreach(var size in new[]{new Size(840,540),new Size(960,650),new Size(1280,800),new Size(1750,1100),new Size(1920,1080)}){
                int w=(int)size.Width,h=(int)size.Height;
                foreach(bool directory in new[]{false,true}){
                    player.Visibility=directory?Visibility.Collapsed:Visibility.Visible;
                    reader.Visibility=directory?Visibility.Visible:Visibility.Collapsed;
                    marker.Visibility=Visibility.Visible;
                    Layout(root,w,h);
                    double stripBottom=chrome==null?Bottom(directory?(FrameworkElement)reader:player,root):Bottom(chrome,root);
                    int rows=Math.Max(1,(int)Math.Ceiling(stripBottom));
                    var exposed=RenderBand(root,w,h,rows);
                    int hit=SentinelCount(exposed);
                    // Simulate asynchronous reader completion/visibility changes without
                    // altering layout size: no pixel in the chrome should change.
                    marker.Visibility=Visibility.Hidden;
                    Layout(root,w,h);
                    var completed=RenderBand(root,w,h,rows);
                    int changed=PixelDifference(exposed,completed);
                    if(SentinelCount(completed)!=0)throw new InvalidOperationException("Marker persists after completion.");
                    totalHits+=hit;cases++;
                    Console.WriteLine("{0}x{1} {2}: chrome bottom={3:F1}, sentinel pixels={4}, changed on completion={5}",w,h,directory?"reader":"player",stripBottom,hit,changed);
                    if(!expectBleed){
                        if(chrome==null||background==null)throw new InvalidOperationException("Missing isolated chrome/background hosts.");
                        if(hit!=0||changed!=0)throw new InvalidOperationException("A background surface is visible through the chrome.");
                        if(Math.Abs(chrome.ActualWidth-root.ActualWidth)>.5)throw new InvalidOperationException("Chrome does not fill the window width.");
                        if(Top(background,root)+.5<stripBottom)
                            throw new InvalidOperationException("The background-host rectangle intersects the chrome.");
                        if(background.IsHitTestVisible||background.Opacity!=0)
                            throw new InvalidOperationException("Background host must not be painted or receive input.");
                    }
                }
            }
            // Remove the root-level adversarial marker and confirm the actual
            // background-reader host also cannot paint above or through chrome.
            root.Children.Remove(marker);
            if(!expectBleed){
                background.Children.Add(Marker());
                Layout(root,1280,800);
                if(SentinelCount(RenderBand(root,1280,800,(int)Math.Ceiling(Bottom(chrome,root))))!=0)
                    throw new InvalidOperationException("The isolated reader paints into the toolbar.");
                // Check that the normal native controls remain input-capable.
                if(!chrome.IsHitTestVisible||!deck.IsHitTestVisible||!player.IsHitTestVisible||!reader.IsHitTestVisible||
                    !Get<WrapPanel>(window,"actions").IsHitTestVisible||!Get<WrapPanel>(window,"tabActions").IsHitTestVisible||
                    !Get<Button>(window,"playerBack").IsHitTestVisible)
                    throw new InvalidOperationException("A normal toolbar became non-interactive.");
                // Opening the right-side creator-links drawer must not take
                // space out of the full-width chrome or enter its rectangle.
                var drawer=Get<ScrollViewer>(window,"drawer");
                drawer.Visibility=Visibility.Visible;
                Layout(root,1280,800);
                if(Math.Abs(chrome.ActualWidth-root.ActualWidth)>.5||
                    Top(drawer,root)+.5<Bottom(chrome,root))
                    throw new InvalidOperationException("The drawer intersects or narrows the chrome.");
                drawer.Visibility=Visibility.Collapsed;
                // Exercise the real floating-transport reparent method without
                // entering fullscreen or initializing a WebView. It is used
                // during high-quality playback fullscreen/return.
                var transport=Get<StackPanel>(window,"transport");
                var clickArea=Get<Border>(window,"clickArea");
                var site=window.GetType().GetField("site",fields).GetValue(window);
                var screenField=window.GetType().GetField("screen",fields);
                var floatControls=window.GetType().GetMethod("FloatControls",fields);
                screenField.SetValue(window,site);
                floatControls.Invoke(window,new object[]{true});
                if(transport.Parent!=root||Panel.GetZIndex(transport)<=Panel.GetZIndex(clickArea))
                    throw new InvalidOperationException("Floating controls lost their overlay order.");
                floatControls.Invoke(window,new object[]{false});
                if(transport.Parent!=frame||frame.Children.IndexOf(chrome)!=0||
                    frame.Children.IndexOf(transport)<=frame.Children.IndexOf(chrome))
                    throw new InvalidOperationException("Transport return changed chrome ordering.");
                screenField.SetValue(window,null);
                transport.Visibility=Visibility.Collapsed;
                Layout(root,1280,800);
                Console.WriteLine("PASS native input flags, drawer spacing, transport reparent/order");
                // Library mode must not reserve a ghost native toolbar.
                deck.Visibility=player.Visibility=reader.Visibility=Visibility.Collapsed;
                Layout(root,1280,800);
                if(chrome.ActualHeight>.5)throw new InvalidOperationException("Collapsed chrome reserves space.");
            }
            if(expectBleed&&totalHits==0)throw new InvalidOperationException("Baseline bleed was not reproduced.");
            Console.WriteLine("PASS cases={0} totalSentinelPixels={1} expectBleed={2}",cases,totalHits,expectBleed);
            return 0;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}
