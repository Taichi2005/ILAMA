using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

// Only the isolated, synthetic test profile may enable this tab design fixture.
// It reuses real tab chips, close handlers, drag handling and native layout,
// with no service URLs or account data.
partial class Luma {
    static bool TabDesignFixtureRequested {
        get { return IlamaLanguage.Isolated && Environment.GetCommandLineArgs().Contains("--tab-design-fixture"); }
    }
    static bool TabDesignBaselineRequested {
        get { return TabDesignFixtureRequested && Environment.GetCommandLineArgs().Contains("--tab-design-baseline"); }
    }
    readonly System.Windows.Threading.DispatcherTimer tabFixtureClock=
        new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(280)};
    string tabFixtureSignature="";
    string TabFixtureLog {get{return Path.Combine(folder,"tab-design-fixture.jsonl");}}
    void ConfigureTabDesignFixtureWindow(){
        if(!TabDesignFixtureRequested)return;
        var args=Environment.GetCommandLineArgs();
        if(args.Contains("--overlay-noactivate")){ShowActivated=false;ShowInTaskbar=false;}
        var value=args.FirstOrDefault(a=>a.StartsWith("--overlay-size=",StringComparison.Ordinal));
        if(value!=null){
            int w,h;var dims=value.Substring("--overlay-size=".Length).Split('x');
            if(dims.Length==2&&Int32.TryParse(dims[0],out w)&&Int32.TryParse(dims[1],out h)){
                Width=Math.Max(840,Math.Min(1920,w));Height=Math.Max(540,Math.Min(1440,h));
            }
        }
        if(args.Contains("--tab-secondary")){
            var monitors=System.Windows.Forms.Screen.AllScreens;
            var monitor=monitors.Where(s=>!s.Primary).OrderByDescending(s=>(long)s.WorkingArea.Width*s.WorkingArea.Height).FirstOrDefault();
            if(monitor!=null){
                var scale=Math.Max(.5,System.Windows.Forms.Screen.PrimaryScreen.Bounds.Width/SystemParameters.PrimaryScreenWidth);
                WindowStartupLocation=WindowStartupLocation.Manual;
                Left=(monitor.WorkingArea.Left+16)/scale;
                Top=(monitor.WorkingArea.Top+16)/scale;
            }
        }
    }
    void ActivateTabDesignFixture(PageTab p){
        if(!TabDesignFixtureRequested||closed||p==null||!pages.Contains(p))return;
        if(p.Group!=null)p.Group.Folded=false;
        activePage=p;p.LastActive=++tabSequence;
        // Only the first tab has a loaded synthetic document. Other chips have
        // deliberately empty views; keep the local library visible for those.
        bool front=p.View==idlePlayer&&idlePlayer.CoreWebView2!=null;
        ShowPart(home,!front);ShowPart(site,front);
        ShowPart(bar,true);ShowPart(tabSurface,false);ShowPart(tabBar,false);
        PaintTabs();
    }
    bool FixtureCloseHit(Button b){
        if(b==null||!b.IsVisible||b.ActualWidth<=0||b.ActualHeight<=0||!b.IsHitTestVisible)return false;
        try{
            var center=b.TranslatePoint(new Point(b.ActualWidth/2,b.ActualHeight/2),rootView);
            DependencyObject hit=rootView.InputHitTest(center) as DependencyObject;
            while(hit!=null){
                if(hit==b)return true;
                if(!(hit is Visual)&&!(hit is System.Windows.Media.Media3D.Visual3D))return false;
                hit=VisualTreeHelper.GetParent(hit);
            }
        }catch{}
        return false;
    }
    void TabFixtureRecord(string stage){
        if(closed||!TabDesignFixtureRequested)return;
        try{
            UpdateLayout();
            var signature=String.Join(",",pages.Select(p=>p.Sequence))+"|"+(activePage==null?0:activePage.Sequence)+"|"+
                rootView.ActualWidth+"|"+(Keyboard.FocusedElement==null?"":Keyboard.FocusedElement.GetType().Name);
            if(stage=="changed"&&signature==tabFixtureSignature)return;
            tabFixtureSignature=signature;
            var chips=new List<object>();
            foreach(var box in strip.Children.OfType<Border>()){
                var p=box.Tag as PageTab;var row=box.Child as DockPanel;
                if(p==null||row==null||row.Children.Count==0)continue;
                var close=row.Children[0] as Button;
                if(close==null)continue;
                var icon=close.Content as FrameworkElement;
                chips.Add(new{sequence=p.Sequence,title=p.Title,active=p==activePage,
                    tab=FixtureBounds(box),caption=FixtureBounds(p.Caption),button=FixtureBounds(close),
                    icon=icon==null?null:FixtureBounds(icon),height=close.ActualHeight,width=close.ActualWidth,
                    iconWidth=icon==null?0:icon.ActualWidth,iconHeight=icon==null?0:icon.ActualHeight,
                    name=System.Windows.Automation.AutomationProperties.GetName(close),
                    enabled=close.IsEnabled,visible=close.IsVisible,hit=FixtureCloseHit(close),
                    focus=close.IsKeyboardFocused,focusable=close.Focusable,
                    tabHit=box.IsHitTestVisible,tabOpacity=box.Opacity});
            }
            File.AppendAllText(TabFixtureLog,json.Serialize(new{stage,baseline=TabDesignBaselineRequested,language=IlamaLanguage.Current,
                width=rootView.ActualWidth,height=rootView.ActualHeight,deck=FixtureBounds(tabDeck),
                active=activePage==null?0:activePage.Sequence,order=pages.Select(p=>p.Sequence).ToArray(),chips,
                controls=new{library=FixtureBounds(libraryTab),plus=FixtureBounds(plusTab),groups=FixtureBounds(groupMenu),
                    list=FixtureBounds(tabMenu),left=FixtureBounds(leftTabs),right=FixtureBounds(rightTabs)},
                groupHeaders=strip.Children.OfType<Button>().Select(b=>FixtureBounds(b)).ToArray(),
                scroll=FixtureBounds(tabScroll),scrollOffset=tabScroll.HorizontalOffset,scrollViewport=tabScroll.ViewportWidth,
                blockedRequests=overlayFixtureBlocked})+Environment.NewLine);
        }catch(Exception ex){
            File.AppendAllText(TabFixtureLog,json.Serialize(new{stage="error",message=ex.GetType().Name+": "+ex.Message})+Environment.NewLine);
        }
    }
    async Task RunTabDesignFixture(CoreWebView2Environment env){
        if(!TabDesignFixtureRequested)return;
        Title="ILAMA - synthetic tab design fixture";
        try{
            int count=7,parsed;
            var option=Environment.GetCommandLineArgs().FirstOrDefault(a=>a.StartsWith("--tab-design-count=",StringComparison.Ordinal));
            if(option!=null&&Int32.TryParse(option.Substring("--tab-design-count=".Length),out parsed))count=Math.Max(1,Math.Min(12,parsed));
            var titles=new[]{"Fixture page A","Fixture page B","Synthetic long title for truncation and alignment",
                "架空の長い作品タイトルとタブ表示検証用","简体中文示例长标题","繁體中文測試長標題","한국어 합성 긴 제목 확인"};
            var front=site;
            ShowPart(home,false);ShowPart(front,true);ShowPart(splash,false);
            await OpenOverlayFixtureView(front,env,foregroundFixture);
            for(int i=0;i<count;i++){
                var title=i<titles.Length?titles[i]:"Fixture page "+(i+1);
                var item=new PageTab{Title=title,Kind=OfficialTab,Sequence=i+1,Address="about:blank",
                    View=i==0?front:new WebView2CompositionControl()};
                if(i==0)item.Ready=Task.FromResult(true);
                pages.Add(item);
            }
            if(Environment.GetCommandLineArgs().Contains("--tab-design-group")&&count>3){
                var g=new TabGroup{Name="Fixture group",Color=1};groups.Add(g);
                foreach(var item in pages.Skip(1).Take(3))item.Group=g;
            }
            activePage=pages[0];PaintTabs();ShowPart(tabDeck,true);ShowPart(bar,true);ShowPart(tabBar,false);
            status.Text="Synthetic foreground / tab design test";
            actions.IsHitTestVisible=false;tabBar.IsHitTestVisible=false;
            PreviewKeyDown+=(s,e)=>{if(e.Key==Key.F9&&!closed){e.Handled=true;TabFixtureRecord("manual");}};
            tabFixtureClock.Tick+=(s,e)=>TabFixtureRecord("changed");
            Closed+=(s,e)=>tabFixtureClock.Stop();
            await Task.Delay(300);TabFixtureRecord("ready");tabFixtureClock.Start();
            if(Environment.GetCommandLineArgs().Contains("--tab-auto-exit")){
                await Task.Delay(1800);if(!closed){TabFixtureRecord("done");Close();}
            }
        }catch(Exception ex){
            if(!closed)File.AppendAllText(TabFixtureLog,json.Serialize(new{stage="error",message=ex.GetType().Name+": "+ex.Message})+Environment.NewLine);
        }
    }
}
