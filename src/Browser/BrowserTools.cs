using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

partial class Luma {
    Button playerBack,playerForward,moreIwara;
    void CompactTool(Button b){
        b.FontSize=13;b.MinHeight=34;b.Margin=new Thickness(2);
        b.Padding=new Thickness(11,5,11,5);
    }
    void StyleHistory(Button back,Button forward,Button reload){
        back.ToolTip=IlamaLanguage.T("前のページへ　Alt + ←");
        forward.ToolTip=IlamaLanguage.T("次のページへ　Alt + →");
        foreach(var button in new[]{back,forward}){
            button.FontWeight=FontWeights.SemiBold;
            button.IsEnabled=false;
            ToolTipService.SetShowOnDisabled(button,true);
        }
        reload.ToolTip=IlamaLanguage.T("再読み込み　F5 / Ctrl + R");
        reload.Content=LineIcon("M 15,6 A 7,7 0 1 0 15.5,12 M 15,1.7 L 15,6.2 10.5,6.2",18);
        System.Windows.Automation.AutomationProperties.SetName(reload,IlamaLanguage.T("再読み込み"));
    }
    System.Windows.Shapes.Path LineIcon(string path,double size){
        return new System.Windows.Shapes.Path{Data=Geometry.Parse(path),Stretch=Stretch.Uniform,
             Width=size,Height=size,Stroke=Ink("#F4F4FC"),StrokeThickness=2,StrokeLineJoin=PenLineJoin.Round,
             StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round};
    }
    void IwaraMenu(){
        var panel=MenuAt(moreIwara);Heading(panel,"Iwara");
        Option(panel,IlamaLanguage.T("いいねした動画"),()=>Navigate(root+"favorites/videos"));
        Option(panel,IlamaLanguage.T("いいねした画像"),()=>Navigate(root+"favorites/images"));
        Option(panel,IlamaLanguage.T("候補に追加"),()=>Scan(true));
        if(saveVideo.Visibility==Visibility.Visible)Option(panel,IlamaLanguage.T("外部で開く ↗"),External);
    }
    void HistoryState(){
        if(activePage==null||activePage.Kind!=OfficialTab)return;
        var w=site.CoreWebView2;
        playerBack.IsEnabled=w!=null&&(w.CanGoBack||activePage.Parent!=null);
        playerForward.IsEnabled=w!=null&&w.CanGoForward;
    }
    void GoHistory(bool forward){
        var p=activePage;
        if(p==null)return;
        bool official=p.Kind==OfficialTab;
        var w=(official?site:p.View).CoreWebView2;
        if(w==null)return;
        if(forward){if(w.CanGoForward&&(p.Kind!=4||!InSubpage))w.GoForward();return;}
        if(p.Kind==4&&InSubpage&&!servicePage){ReturnToWork();return;}
        if(w.CanGoBack&&(p.Kind!=4||servicePage)){w.GoBack();return;}
        if(p.Kind==4&&servicePage){ReturnToWork();return;}
        if(p.Parent!=null)ActivatePage(p.Parent);
        else if(p.Kind==4)ShowSite(false);
    }
    void StepTab(int direction){
        var order=OrderedPages().ToList();
        int n=order.IndexOf(activePage)+direction;
        if(activePage==null||n<0||n>=order.Count)return;
        MovePage(activePage,order[n].Group,order[n],direction>0);
    }

    Button leftTabs,rightTabs,dragSource;
    FrameworkElement mark;
    Brush previousBrush;
    PageTab dragging;
    TabGroup movingGroup;
    bool afterMark;
    bool draggingNow;
    readonly System.Windows.Threading.DispatcherTimer dragClock=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(60)};
    Button ScrollButton(bool right){
        var b=StripButton("",()=>tabScroll.ScrollToHorizontalOffset(tabScroll.HorizontalOffset+(right?1:-1)*Math.Max(120,tabScroll.ViewportWidth*.72)),right?IlamaLanguage.T("右のタブを表示"):IlamaLanguage.T("左のタブを表示"));
        b.Content=LineIcon(right?"M 1,1 L 7,7 1,13":"M 7,1 L 1,7 7,13",15);
        CompactTabChrome(b);b.Width=TabDesignBaselineRequested?30:TabScrollWidth;b.Padding=new Thickness(0);
        DockPanel.SetDock(b,right?Dock.Right:Dock.Left);tabDeck.Children.Add(b);
        ShowPart(b,false);return b;
    }
    void ScrollState(){
        leftTabs.IsEnabled=tabScroll.HorizontalOffset>0.5;
        rightTabs.IsEnabled=tabScroll.HorizontalOffset+.5<tabScroll.ScrollableWidth;
        // Don't leave a working close button for a mostly clipped tab.
        foreach(var box in strip.Children.OfType<Border>()){
            double x=box.TranslatePoint(new Point(),tabScroll).X;
            double end=x+box.ActualWidth;
            double visible=Math.Min(tabScroll.ViewportWidth,end)-Math.Max(0,x);
            bool whole=x>=-1&&end<=tabScroll.ViewportWidth+1;
            box.Opacity=whole?1:visible>=60?.62:0;
            box.IsHitTestVisible=visible>=60;
            var close=(Button)((DockPanel)box.Child).Children[0];
            close.Visibility=whole?Visibility.Visible:Visibility.Hidden;
        }
    }
    void FitTabs(){
        if(leftTabs==null)return;
        var tabs=strip.Children.OfType<Border>().ToList();
        double width=tabScroll.ActualWidth+(leftTabs.Visibility==Visibility.Visible?TabLayoutScrollPairWidth:0);
        foreach(var h in strip.Children.OfType<Button>()){
            h.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));width-=h.DesiredSize.Width;
        }
        bool overflow=width<tabs.Count*TabLayoutMinWidth;
        ShowPart(leftTabs,overflow);ShowPart(rightTabs,overflow);
        double size=Math.Min(TabLayoutMaxWidth,Math.Max(TabLayoutMinWidth,Math.Floor(width/Math.Max(1,tabs.Count))));
        foreach(var box in tabs)((PageTab)box.Tag).Caption.Width=size-TabLayoutFixedWidth;
        RevealSelected();
    }
    void WireDrag(Button handle,PageTab page,TabGroup group){
        Point start=new Point();
        handle.PreviewMouseLeftButtonDown+=(s,e)=>{
            if(dragSource!=null)CancelDrag();
            dragSource=handle;dragging=page;movingGroup=group;
            start=e.GetPosition(tabScroll);
        };
        handle.PreviewMouseMove+=(s,e)=>{
            if(dragSource!=handle||!handle.IsMouseCaptured||e.LeftButton!=MouseButtonState.Pressed)return;
            var pt=e.GetPosition(tabScroll);
            if(!draggingNow&&Math.Abs(pt.X-start.X)<SystemParameters.MinimumHorizontalDragDistance+3)return;
            draggingNow=true;handle.Cursor=Cursors.SizeWE;handle.Opacity=.55;
            dragClock.Start();UpdateDrop(pt,false);e.Handled=true;
        };
        handle.PreviewMouseLeftButtonUp+=(s,e)=>{
            if(dragSource!=handle||!draggingNow)return;
            UpdateDrop(e.GetPosition(tabScroll),false);
            var target=mark==null?null:mark.Tag;
            bool after=afterMark;
            e.Handled=true;CancelDrag();
            if(target==null)return;
            var tab=target as PageTab;
            var dest=tab==null?(TabGroup)target:tab.Group;
            if(page!=null){
                if(tab!=page)MovePage(page,dest,tab,after);
            }else if(group!=dest){
                groups.Remove(group);
                if(dest==null)groups.Add(group);
                else groups.Insert(groups.IndexOf(dest)+(after?1:0),group);
                PaintTabs();
            }
        };
        handle.LostMouseCapture+=(s,e)=>{if(handle==dragSource)CancelDrag();};
    }
    void ClearMark(){
        if(mark==null)return;
        var box=mark as Border;
        if(box!=null){box.BorderBrush=previousBrush;box.BorderThickness=new Thickness(1,1,1,2);}
        else ((Button)mark).Background=previousBrush;
        mark=null;
    }
    void UpdateDrop(Point pt,bool timer){
        if(pt.Y< -8||pt.Y>tabScroll.ActualHeight+8||pt.X< -5||pt.X>tabScroll.ActualWidth+5){ClearMark();return;}
        if(timer){
            double delta=pt.X<26?-24:pt.X>tabScroll.ActualWidth-26?24:0;
            if(delta!=0)tabScroll.ScrollToHorizontalOffset(tabScroll.HorizontalOffset+delta);
        }
        foreach(FrameworkElement element in strip.Children){
            double x=element.TranslatePoint(new Point(),tabScroll).X;
            if(pt.X<x-2||pt.X>x+element.ActualWidth+2)continue;
            bool after=pt.X>x+element.ActualWidth*.5;
            if(mark==element&&after==afterMark)return;
            ClearMark();
            if(!element.IsHitTestVisible||element.Tag==dragging||element.Tag==movingGroup)return;
            mark=element;afterMark=after;
            var box=element as Border;
            if(box!=null){
                previousBrush=box.BorderBrush;box.BorderBrush=Ink("#FFB4CE");
                box.BorderThickness=new Thickness(after?1:4,1,after?4:1,2);
            }else{
                previousBrush=((Button)element).Background;
                ((Button)element).Background=Ink("#63445D");
            }
            return;
        }
        ClearMark();
    }
    void CancelDrag(){
        dragClock.Stop();ClearMark();
        var handle=dragSource;dragSource=null;draggingNow=false;dragging=null;movingGroup=null;
        if(handle==null)return;
        handle.Cursor=Cursors.Hand;handle.Opacity=1;
        if(handle.IsMouseCaptured)handle.ReleaseMouseCapture();
    }
}
