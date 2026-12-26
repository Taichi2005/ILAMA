using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;

internal static class TabCloseShellProbe {
    const BindingFlags Flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    static T Get<T>(object obj,string name) where T:class {return obj.GetType().GetField(name,Flags).GetValue(obj) as T;}
    static void Set(object obj,string name,object value){obj.GetType().GetField(name,Flags).SetValue(obj,value);}
    static void Call(object obj,string name){obj.GetType().GetMethod(name,Flags).Invoke(obj,null);}
    static void Require(bool ok,string message){if(!ok)throw new InvalidOperationException(message);}
    static void Layout(object window,FrameworkElement root,int w,int h){
        root.Measure(new Size(w,h));root.Arrange(new Rect(0,0,w,h));root.UpdateLayout();
        Call(window,"FitTabs");
        root.Measure(new Size(w,h));root.Arrange(new Rect(0,0,w,h));root.UpdateLayout();Call(window,"ScrollState");
    }
    static Rect Bounds(FrameworkElement x,FrameworkElement root){return new Rect(x.TranslatePoint(new Point(0,0),root),x.RenderSize);}
    static bool Within(DependencyObject child,DependencyObject parent){
        for(var p=child;p!=null;p=VisualTreeHelper.GetParent(p))if(p==parent)return true;
        return false;
    }
    static bool Hit(FrameworkElement root,Button button,Point local){
        var p=button.TranslatePoint(local,root);
        var hit=root.InputHitTest(p) as DependencyObject;
        if(hit!=null&&Within(hit,button))return true;
        var visual=VisualTreeHelper.HitTest(root,p);
        return visual!=null&&Within(visual.VisualHit,button);
    }
    static double Linear(byte v){double s=v/255.0;return s<=.04045?s/12.92:Math.Pow((s+.055)/1.055,2.4);}
    static double Luminance(Color c){return .2126*Linear(c.R)+.7152*Linear(c.G)+.0722*Linear(c.B);}
    static double Contrast(Color a,Color b){
        double x=Luminance(a),y=Luminance(b);return (Math.Max(x,y)+.05)/(Math.Min(x,y)+.05);
    }
    static Color Of(Brush b){return ((SolidColorBrush)b).Color;}
    static Color TriggerBrush(Button b,DependencyProperty state,DependencyProperty property,string target){
        var t=b.Template.Triggers.OfType<Trigger>().Single(x=>x.Property==state);
        return Of((Brush)t.Setters.OfType<Setter>().Single(x=>x.Property==property&&(target==null?String.IsNullOrEmpty(x.TargetName):x.TargetName==target)).Value);
    }
    static void WriteStrip(FrameworkElement root,FrameworkElement deck,int width,int dpi,string path){
        int h=(int)Math.Ceiling(Bounds(deck,root).Bottom+deck.Margin.Bottom+2);
        double scale=dpi/96.0;
        var bmp=new RenderTargetBitmap((int)Math.Ceiling(width*scale),(int)Math.Ceiling(h*scale),dpi,dpi,PixelFormats.Pbgra32);
        bmp.Render(root);
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bmp));
        using(var stream=File.Create(path))encoder.Save(stream);
    }
    [STAThread] static int Main(string[] args){
        try{
            string app=args.Single(a=>a.StartsWith("--app=",StringComparison.Ordinal)).Substring(6);
            string output=args.Single(a=>a.StartsWith("--output=",StringComparison.Ordinal)).Substring(9);
            bool baseline=args.Contains("--expect-baseline"),previous=args.Contains("--expect-previous");
            Require(!baseline||!previous,"Only one reference mode is allowed.");
            bool compact=!baseline&&!previous;
            double targetSize=baseline?34:previous?28:29,iconSize=baseline?16:13;
            double expectedFixed=baseline?54:previous?49:42,expectedChipHeight=compact?32:39;
            string variant=baseline?"legacy":previous?"close-only":"compact";
            Require(args.Any(a=>a.StartsWith("--i18n-test=",StringComparison.Ordinal)),"Isolated profile required.");
            var asm=Assembly.LoadFrom(app);
            var w=(Window)Activator.CreateInstance(asm.GetType("Luma",true),true);
            var root=Get<Grid>(w,"rootView");var strip=Get<StackPanel>(w,"strip");var deck=Get<DockPanel>(w,"tabDeck");
            var scroll=Get<ScrollViewer>(w,"tabScroll");var pages=Get<IList>(w,"pages");
            var groups=Get<IList>(w,"groups");
            var pageType=w.GetType().GetNestedType("PageTab",BindingFlags.NonPublic);
            var groupType=w.GetType().GetNestedType("TabGroup",BindingFlags.NonPublic);
            var group=Activator.CreateInstance(groupType,true);Set(group,"Name","Fixture group");Set(group,"Color",0);
            var all=new List<object>();
            string[] titles={"Demo A — a very long synthetic title for ellipsis","Fixture B","架空の非常に長い作品名を確認するテスト","合成资料标题示例","繁體中文長標題測試","한국어 가상 작품 제목 확인용"};
            for(int i=0;i<14;i++){
                var p=Activator.CreateInstance(pageType,true);
                Set(p,"Kind",5);Set(p,"Sequence",i+1);Set(p,"Title",titles[i%titles.Length]+" "+(i+1));
                Set(p,"Address","about:blank");all.Add(p);
            }
            w.Content=null; // never show Window; no Loaded or WebView initialization
            int cases=0,hitTests=0,hidden=0,allVisible=0;double minNormal=100,minHover=100,minPressed=100,minFocus=100;
            double minCaption=1e6,maxCaption=0,minHeight=1e6,maxHeight=0,minDeck=1e6,maxDeck=0;
            foreach(int count in new[]{3,7,14}){
                pages.Clear();groups.Clear();
                foreach(var p in all)Set(p,"Group",null);
                if(count>=7){groups.Add(group);Set(all[0],"Group",group);Set(all[1],"Group",group);}
                foreach(var p in all.Take(count))pages.Add(p);
                Set(w,"activePage",all[0]);Call(w,"PaintTabs");
                foreach(int width in new[]{840,960,1280,1750,1920}){
                    scroll.ScrollToHorizontalOffset(0);Layout(w,root,width,700);
                    if(count==14&&width==840){
                        scroll.ScrollToHorizontalOffset(24);Layout(w,root,width,700);
                    }
                    int visibleHere=0;
                    minDeck=Math.Min(minDeck,deck.ActualHeight);maxDeck=Math.Max(maxDeck,deck.ActualHeight);
                    Require(Math.Abs(deck.ActualHeight-(compact?34:41))<1.1,"Tab deck height is not the expected compact/reference height.");
                    if(compact){
                        foreach(var control in deck.Children.OfType<Button>().Concat(strip.Children.OfType<Button>()).Where(x=>x.Visibility==Visibility.Visible)){
                            Require(Math.Abs(control.ActualHeight-30)<.1,"Compact tab-strip control has wrong height.");
                            Require(Math.Abs((Bounds(control,root).Top+control.ActualHeight/2)-(Bounds(deck,root).Top+deck.ActualHeight/2))<=1.1,"Tab-strip control is not centered.");
                        }
                    }
                    foreach(var box in strip.Children.OfType<Border>()){
                        var row=(DockPanel)box.Child;var close=(Button)row.Children[0];var label=(Button)row.Children[1];
                        var glyph=(System.Windows.Shapes.Path)close.Content;var caption=(TextBlock)label.Content;
                        double target=targetSize,icon=iconSize;
                        Require(Math.Abs(close.ActualWidth-target)<.1&&Math.Abs(close.ActualHeight-target)<.1,"Hit-target dimensions wrong.");
                        Require(Math.Abs(glyph.Width-icon)<.1&&Math.Abs(glyph.Height-icon)<.1,"Glyph dimensions wrong.");
                        Require(caption.TextTrimming==TextTrimming.CharacterEllipsis,"Caption no longer ellipsizes.");
                        var cr=Bounds(close,root);var lr=Bounds(label,root);
                        Require(cr.Left+.5>=lr.Right,"Caption and close hit-target rectangles overlap.");
                        Require(Math.Abs(cr.Top+cr.Height/2-(lr.Top+lr.Height/2))<1.6,"Close alignment off center.");
                        Require(Math.Abs(box.ActualHeight-expectedChipHeight)<.1,"Tab chip height mismatch.");
                        Require(Math.Abs(box.ActualWidth+box.Margin.Left+box.Margin.Right-caption.Width-expectedFixed)<1.1,"FitTabs width formula mismatch.");
                        if(compact){
                            Require(close.Margin==new Thickness(0)&&close.VerticalAlignment==VerticalAlignment.Stretch,"Close target has unnecessary margin or does not stretch.");
                            Require(Math.Abs(close.ActualHeight-row.ActualHeight)<.1&&Math.Abs(cr.Top-Bounds(row,root).Top)<.1,"Close does not occupy the full inner row height.");
                            Require(caption.FontSize==13,"Compact caption font was reduced.");
                        }
                        minCaption=Math.Min(minCaption,caption.Width);maxCaption=Math.Max(maxCaption,caption.Width);
                        minHeight=Math.Min(minHeight,box.ActualHeight);maxHeight=Math.Max(maxHeight,box.ActualHeight);
                        var x=box.TranslatePoint(new Point(0,0),scroll).X;var end=x+box.ActualWidth;
                        bool whole=x>=-1&&end<=scroll.ViewportWidth+1;
                        Require(close.Visibility==(whole?Visibility.Visible:Visibility.Hidden),"Clipped tab close button not hidden.");
                        if(!whole){hidden++;continue;}
                        visibleHere++;allVisible++;
                        Require(close.Focusable&&close.IsHitTestVisible&&close.IsTabStop,"Visible close is not keyboard/pointer reachable.");
                        Require(System.Windows.Automation.AutomationProperties.GetName(close).Length>0&&close.ToolTip!=null,"Missing accessible label/tooltip.");
                        Require(Hit(root,close,new Point(target/2,target/2)),"Close center does not hit its own button.");
                        hitTests++;
                        if(!baseline){
                            foreach(var p in new[]{new Point(1,1),new Point(target-1,1),new Point(1,target-1),new Point(target-1,target-1)}){
                                Require(Hit(root,close,p),"Compact rectangular target loses a corner.");hitTests++;
                            }
                            Require(Of(close.Background).A==0,"Resting close still paints a separate block.");
                            Require(close.ReadLocalValue(Control.ForegroundProperty)==DependencyProperty.UnsetValue,"Local Foreground blocks template interaction state.");
                            Color bg=Of(box.Background),fg=Of(close.Foreground);
                            minNormal=Math.Min(minNormal,Contrast(bg,fg));
                            minHover=Math.Min(minHover,Contrast(TriggerBrush(close,UIElement.IsMouseOverProperty,Border.BackgroundProperty,"CloseSurface"),TriggerBrush(close,UIElement.IsMouseOverProperty,Control.ForegroundProperty,null)));
                            minPressed=Math.Min(minPressed,Contrast(TriggerBrush(close,Button.IsPressedProperty,Border.BackgroundProperty,"CloseSurface"),TriggerBrush(close,Button.IsPressedProperty,Control.ForegroundProperty,null)));
                            minFocus=Math.Min(minFocus,Contrast(bg,TriggerBrush(close,UIElement.IsKeyboardFocusedProperty,Border.BorderBrushProperty,"CloseSurface")));
                            Require(close.FocusVisualStyle==null,"Unexpected duplicate focus visual.");
                        }
                    }
                    if(count==3&&width==1280||count==7&&width==840){
                        string name=variant+(count==7?"-narrow":"-wide");
                        foreach(int dpi in new[]{96,144,192})
                            WriteStrip(root,deck,width,dpi,Path.Combine(output,name+(dpi==96?"":"-"+dpi+"dpi")+".png"));
                    }
                    Console.WriteLine("LAYOUT variant={0} tabs={1} width={2} fullVisible={3} viewport={4:F1} deck={5:F1}",variant,count,width,visibleHere,scroll.ViewportWidth,deck.ActualHeight);
                    cases++;
                }
            }
            Require(hidden>0,"Overflow/partial tabs were not exercised.");
            if(!baseline)Require(minNormal>=4.5&&minHover>=4.5&&minPressed>=4.5&&minFocus>=3,"Insufficient interaction contrast.");
            // Invoke the actual button Click handler and existing middle-click
            // handler against inactive synthetic tabs. No real PageTab.View.
            pages.Clear();groups.Clear();foreach(var p in all)Set(p,"Group",null);
            foreach(var p in all.Take(3))pages.Add(p);Set(w,"activePage",all[0]);
            Call(w,"PaintTabs");scroll.ScrollToHorizontalOffset(0);Layout(w,root,1280,700);
            var targetBox=strip.Children.OfType<Border>().Single(x=>x.Tag==all[1]);
            var targetClose=(Button)((DockPanel)targetBox.Child).Children[0];
            targetClose.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,targetClose));
            Require(pages.Count==2&&!pages.Contains(all[1])&&pages.Contains(all[0]),"Close handler removed wrong tab.");
            Layout(w,root,1280,700);
            targetBox=strip.Children.OfType<Border>().Single(x=>x.Tag==all[2]);
            var middle=(Button)((DockPanel)targetBox.Child).Children[1];
            middle.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice,Environment.TickCount,MouseButton.Middle){RoutedEvent=UIElement.PreviewMouseDownEvent,Source=middle});
            Require(pages.Count==1&&pages[0]==all[0],"Existing middle-click handler did not remove exactly the synthetic tab.");
            Console.WriteLine("PASS variant={0} cases={1} hit points={2} fullVisible={3} hidden/clipped={4} close={5} glyph={6} caption={7:F1}..{8:F1} tabHeight={9:F1}..{10:F1} deckHeight={11:F1}..{12:F1} handler+middle=PASS",variant,cases,hitTests,allVisible,hidden,targetSize,iconSize,minCaption,maxCaption,minHeight,maxHeight,minDeck,maxDeck);
            if(!baseline)Console.WriteLine("Minimum contrast normal={0:F2}:1 hover={1:F2}:1 pressed={2:F2}:1 focus={3:F2}:1",minNormal,minHover,minPressed,minFocus);
            return 0;
        }catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
    }
}
