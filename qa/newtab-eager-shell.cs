using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// No Window.Show, no Loaded event or WebView initialization. Probe the actual
// WPF chrome, content viewport, EagerHost presentation helper and close path
// using bright synthetic surfaces in place of renderer output.
static class NewTabEagerShellProbe {
    const BindingFlags F=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    static object G(object o,string name){return o.GetType().GetField(name,F).GetValue(o);}
    static void S(object o,string name,object value){o.GetType().GetField(name,F).SetValue(o,value);}
    static object C(object o,string name,params object[] args){return o.GetType().GetMethod(name,F).Invoke(o,args);}
    static void Require(bool b,string message){if(!b)throw new Exception(message);}
    static Rect Bounds(FrameworkElement v,FrameworkElement root){return new Rect(v.TranslatePoint(new Point(),root),v.RenderSize);}
    static void Layout(Window w,FrameworkElement root,int width,int height){
        root.Measure(new Size(width,height));root.Arrange(new Rect(0,0,width,height));root.UpdateLayout();
        C(w,"FitTabs");root.Measure(new Size(width,height));root.Arrange(new Rect(0,0,width,height));root.UpdateLayout();
    }
    static byte[] Pixels(FrameworkElement root,int width,int height){
        var image=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);image.Render(root);
        var bytes=new byte[width*height*4];image.CopyPixels(bytes,width*4,0);return bytes;
    }
    static int Difference(byte[] a,byte[] b,int from,int to){
        int different=0;
        for(int i=from*4;i<to*4;i+=4)if(a[i]!=b[i]||a[i+1]!=b[i+1]||a[i+2]!=b[i+2]||a[i+3]!=b[i+3])different++;
        return different;
    }
    static void Present(Window w,object page,bool shown,bool loaded=false){C(w,"PresentEagerPage",page,shown,loaded);}
    [STAThread] static int Main(string[] args){
        try{
            Require(args.Any(x=>x.StartsWith("--i18n-test=",StringComparison.Ordinal)),"isolated profile required");
            var assembly=Assembly.LoadFrom(args[0]);
            var w=(Window)Activator.CreateInstance(assembly.GetType("Luma",true),true);
            var pt=w.GetType().GetNestedType("PageTab",BindingFlags.NonPublic);
            var viewType=pt.GetField("View",F).FieldType;
            var root=(Grid)G(w,"rootView");var chrome=(StackPanel)G(w,"chromeHost");
            var idle=(FrameworkElement)G(w,"idlePlayer");var viewport=(Grid)idle.Parent;
            var tabs=(Grid)G(w,"tabSurface");var pages=(IList)G(w,"pages");
            w.Content=null;
            Func<int,int,object> create=(kind,seq)=>{
                var p=Activator.CreateInstance(pt,true);S(p,"Kind",kind);S(p,"Sequence",seq);
                S(p,"Address","about:blank");S(p,"Title","Synthetic page "+seq);return p;
            };
            var source=create(5,1);S(source,"View",idle);pages.Add(source);S(w,"activePage",source);
            idle.Visibility=Visibility.Visible;
            ((UIElement)G(w,"home")).Visibility=Visibility.Collapsed;
            ((UIElement)G(w,"splash")).Visibility=Visibility.Collapsed;
            ((UIElement)G(w,"bar")).Visibility=Visibility.Visible;
            tabs.Visibility=Visibility.Collapsed; // directory ancestor is unavailable
            int children=viewport.Children.Count;
            var eager=new[]{create(5,2),create(0,3),create(3,4)};
            var views=new FrameworkElement[eager.Length];
            var hosts=new Grid[eager.Length];
            var focus=new bool[eager.Length];var hit=new bool[eager.Length];
            var colors=new[]{Colors.White,Colors.Lime,Colors.Magenta};
            for(int i=0;i<eager.Length;i++){
                var p=eager[i];var v=(FrameworkElement)Activator.CreateInstance(viewType);
                views[i]=v;focus[i]=v.Focusable;hit[i]=v.IsHitTestVisible;
                var host=new Grid{ClipToBounds=true,Focusable=false};
                hosts[i]=host;S(p,"View",v);S(p,"EagerHost",host);S(p,"BackgroundOpen",true);
                Present(w,p,false,true);
                host.Children.Add(v);
                host.Children.Add(new Border{Background=new SolidColorBrush(colors[i]),IsHitTestVisible=false});
                // Same content-only location as the real NewPage wrapper.
                viewport.Children.Insert(viewport.Children.IndexOf(tabs),host);
                pages.Add(p);
            }
            C(w,"PaintTabs");
            int cases=0,exposed=0;
            foreach(int width in new[]{840,960,1280,1750,1920}){
                const int height=700;
                foreach(var host in hosts)host.Visibility=Visibility.Collapsed;
                Layout(w,root,width,height);
                var baseline=Pixels(root,width,height);
                foreach(var host in hosts)host.Visibility=Visibility.Visible;
                for(int i=0;i<eager.Length;i++)Present(w,eager[i],false,true);
                Layout(w,root,width,height);
                var mixed=Pixels(root,width,height);int leak=Difference(baseline,mixed,0,width*height);exposed+=leak;
                Require(leak==0,"eager surfaces leaked before selection");
                Rect cb=Bounds(chrome,root),vp=Bounds(viewport,root);
                Require(vp.Top>=cb.Bottom-1&&Math.Abs(vp.Width-width)<2,"viewport no longer below opaque chrome");
                for(int i=0;i<eager.Length;i++){
                    var host=hosts[i];var v=views[i];var p=eager[i];var h=Bounds(host,root);
                    Require(host.Parent==viewport&&v.Parent==host&&host.ClipToBounds&&Panel.GetZIndex(host)==-5,"background parent/clip/z invalid");
                    Require(host.Opacity==0&&!host.IsHitTestVisible&&!v.IsHitTestVisible&&!v.Focusable,"background can paint or accept input");
                    Require(KeyboardNavigation.GetTabNavigation(host)==KeyboardNavigationMode.None,"background keyboard traversal alive");
                    Require(v.Visibility==Visibility.Visible&&v.ActualWidth>0&&v.ActualHeight>0&&Math.Abs(h.Height-vp.Height)<1.1&&Math.Abs(h.Width-vp.Width)<1.1,"background renderer has no real content size");
                    Require(tabs.Visibility==Visibility.Collapsed,"ordinary reader marker unexpectedly made visible");
                    Present(w,p,true);Layout(w,root,width,height);
                    Require(v.Parent==host&&host.Parent==viewport&&host.Opacity==1&&Panel.GetZIndex(host)==0&&host.IsHitTestVisible,"selection did not restore same parent/presentation");
                    Require(v.Focusable==focus[i]&&v.IsHitTestVisible==hit[i]&&v.ReadLocalValue(UIElement.FocusableProperty)==DependencyProperty.UnsetValue,"selection did not restore original input behavior");
                    Require(host.ReadLocalValue(KeyboardNavigation.TabNavigationProperty)==DependencyProperty.UnsetValue,"keyboard traversal not restored");
                    var selected=Pixels(root,width,height);
                    int chromePixels=Difference(baseline,selected,0,width*(int)Math.Floor(vp.Top));
                    int contentPixels=Difference(baseline,selected,width*(int)Math.Ceiling(vp.Top),width*height);
                    Require(chromePixels==0&&contentPixels>0,"selection did not stay in content viewport");
                    Present(w,p,false);Layout(w,root,width,height);
                    Require(v.Parent==host&&v.Visibility==Visibility.Collapsed&&host.Opacity==0&&!host.IsHitTestVisible,"park not isolated");
                    Require(Difference(baseline,Pixels(root,width,height),0,width*height)==0,"park left a visible surface");
                    Present(w,p,false,true);
                    Layout(w,root,width,height);
                    Require(Object.ReferenceEquals(G(w,"activePage"),source),"visual helper switched active source");
                    Console.WriteLine("PASS {0} DIP kind={1}: background={2:F0}x{3:F0}, leak=0, selected chrome delta=0, content delta={4}",width,G(p,"Kind"),h.Width,h.Height,contentPixels);
                    cases++;
                }
            }
            // Close actual unselected PageTabs; the renderer and its permanent
            // wrapper must both leave the viewport, without disturbing origin.
            for(int i=0;i<eager.Length;i++){
                C(w,"ClosePage",eager[i]);
                Require(!pages.Contains(eager[i])&&hosts[i].Parent==null&&views[i].Parent==null&&G(eager[i],"EagerHost")==null,"close leaves an eager renderer or wrapper attached");
                Require(Object.ReferenceEquals(G(w,"activePage"),source),"background close changed origin");
            }
            Require(pages.Count==1&&viewport.Children.Count==children,"viewport/collection not restored");
            Console.WriteLine("PASS {0} isolated native eager-shell cases; exposed pixels={1}; close lifetime=3/3",cases,exposed);
            return 0;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}
