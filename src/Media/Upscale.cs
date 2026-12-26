using System;
using System.IO;
using System.Windows.Media.Media3D;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using System.Windows.Input;
using Microsoft.Web.WebView2.Wpf;

sealed class Upscaler:ShaderEffect {
    public static readonly DependencyProperty InputProperty=RegisterPixelShaderSamplerProperty("Input",typeof(Upscaler),0,SamplingMode.NearestNeighbor);
    static DependencyProperty Constant(string name,int i){
        return DependencyProperty.Register(name,typeof(Point4D),typeof(Upscaler),new UIPropertyMetadata(new Point4D(),PixelShaderConstantCallback(i)));
    }
    static readonly DependencyProperty SourceBox=Constant("SourceBox",0),OutputBox=Constant("OutputBox",1),Settings=Constant("Settings",2);
    public Upscaler(string file){
        var shader=new PixelShader{ShaderRenderMode=ShaderRenderMode.HardwareOnly};
        using(var stream=File.OpenRead(file))shader.SetStreamSource(stream);
        PixelShader=shader;
        UpdateShaderValue(InputProperty);UpdateShaderValue(SourceBox);UpdateShaderValue(OutputBox);UpdateShaderValue(Settings);
    }
    public void Size(int x,int y,int width,int height,int dw,int dh,int w,int h,double amount){
        SetValue(SourceBox,new Point4D(x,y,width,height));
        SetValue(OutputBox,new Point4D((w-dw)*.5,(h-dh)*.5,dw,dh));
        SetValue(Settings,new Point4D(1.0/w,1.0/h,amount,0));
    }
}
partial class Luma{
    class FrameInfo{
        public int x{get;set;}
        public int y{get;set;}
        public int width{get;set;}
        public int height{get;set;}
        public int w{get;set;}
        public int h{get;set;}
        public int dw{get;set;}
        public int dh{get;set;}
        public int vw{get;set;}
        public int vh{get;set;}
        public int frames{get;set;}
        public int drops{get;set;}
        public double pos{get;set;}
        public double duration{get;set;}
        public double volume{get;set;}
        public bool playing{get;set;}
    }
    Upscaler scaleEffect;
    WebView2CompositionControl screen;
    readonly DispatcherTimer sample=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(320)};
    readonly StackPanel transport=new StackPanel{Margin=new Thickness(10,3,10,7)};
    readonly TextBlock readout=new TextBlock{Foreground=Ink("#95E5D5"),VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(8,0,0,0),TextTrimming=TextTrimming.CharacterEllipsis};
    readonly Slider timeline=new Slider{IsMoveToPointEnabled=true,Margin=new Thickness(4,0,4,4)};
    readonly Slider volume=new Slider{IsMoveToPointEnabled=true,Width=76,Maximum=1,VerticalAlignment=VerticalAlignment.Center,ToolTip=IlamaLanguage.T("音量")};
    Button enhance,playScreen;
    readonly Button[] modes=new Button[3];
    int level=1,session;
    bool polling,adjusting,firstFrame;
    string theaterScript;
    Button Small(Panel p,string text,Action action,bool accent=false){
        var b=Btn(text,action,accent);
        actions.Children.Remove(b);p.Children.Add(b);return b;
    }
    readonly Grid rootView=new Grid();
    readonly DockPanel frame=new DockPanel();
    DateTime mouseAt;
    bool floating;
    readonly Border clickArea=new Border{Background=Brushes.Transparent};
    void FloatControls(bool on){
        if(on==floating)return;
        floating=on;
        clickArea.Margin=new Thickness(0,0,0,on?0:transport.ActualHeight+10);
        if(on){
            frame.Children.Remove(transport);
            transport.VerticalAlignment=VerticalAlignment.Bottom;
            transport.Background=Ink("#ED161622");
            rootView.Children.Add(transport);mouseAt=DateTime.UtcNow;
        }else{
            rootView.Children.Remove(transport);
            transport.ClearValue(VerticalAlignmentProperty);
            transport.ClearValue(Panel.BackgroundProperty);
            frame.Children.Insert(1,transport);ShowPart(transport,screen!=null);
        }
    }
    void InstallCinema(DockPanel frame){
        PreviewMouseMove+=(o,a)=>{if(floating){mouseAt=DateTime.UtcNow;ShowPart(transport,true);}};
        timeline.ToolTip=IlamaLanguage.T("再生位置  ・  ← → で5秒移動");

        rootView.Children.Add(clickArea);
        ShowPart(clickArea,false);

        transport.SizeChanged+=(o,a)=>clickArea.Margin=new Thickness(0,0,0,floating?0:transport.ActualHeight+10);
        clickArea.MouseLeftButtonDown+=(o,a)=>{
            if(screen==null)return;
            ControlScreen("v.paused?v.play().catch(()=>{}):v.pause()");
        };

        DockPanel.SetDock(transport,Dock.Bottom);frame.Children.Add(transport);ShowPart(transport,false);
        transport.Children.Add(timeline);
        var row=new WrapPanel();transport.Children.Add(row);
        playScreen=Small(row,"▶",()=>ControlScreen("v.paused?v.play().catch(()=>{}):v.pause()"));playScreen.Width=42;
        Small(row,IlamaLanguage.T("−10 秒"),()=>ControlScreen("v.currentTime=Math.max(0,v.currentTime-10)"));
        Small(row,IlamaLanguage.T("＋10 秒"),()=>ControlScreen("v.currentTime=Math.min(v.duration,v.currentTime+10)"));
        Small(row,IlamaLanguage.T("音量"),()=>ControlScreen("v.muted=!v.muted")).ToolTip=IlamaLanguage.T("ミュート切替");row.Children.Add(volume);
        for(int i=0;i<3;i++){
            int n=i;
            modes[i]=Small(row,new[]{IlamaLanguage.T("標準"),IlamaLanguage.T("自然"),IlamaLanguage.T("くっきり")}[i],()=>Mode(n));
        }
        modes[0].ToolTip=IlamaLanguage.T("通常の拡大と比較");modes[1].ToolTip=IlamaLanguage.T("なめらかな補間と弱めの輪郭補正");modes[2].ToolTip=IlamaLanguage.T("線画や低画質の映像向け");
        Small(row,IlamaLanguage.T("全画面"),()=>FullScreen(!fullScreen)).ToolTip=IlamaLanguage.T("F11 で切替 ・ Esc で解除");
        Small(row,IlamaLanguage.T("× 戻る"),EndCinema,true);row.Children.Add(readout);
        timeline.ValueChanged+=(o,a)=>{if(!adjusting)ControlScreen("v.currentTime="+Number(a.NewValue));};
        volume.ValueChanged+=(o,a)=>{if(!adjusting)ControlScreen("v.muted=false;v.volume="+Number(a.NewValue));};
        sample.Tick+=(o,a)=>SampleFrame();
        PreviewKeyDown+=(o,a)=>{
            if(screen==null)return;
            if(a.Key==Key.Escape){if(fullScreen)FullScreen(false);else EndCinema();}
            else if(a.Key==Key.F11)FullScreen(!fullScreen);
            else if(a.Key==Key.Space)ControlScreen("v.paused?v.play().catch(()=>{}):v.pause()");
            else if(a.Key==Key.Left||a.Key==Key.Right)ControlScreen("v.currentTime+="+(a.Key==Key.Left?"-5":"5"));
            else return;
            a.Handled=true;
        };
        Closed+=(o,a)=>sample.Stop();
    }
    async void ControlScreen(string command){
        if(screen==null)return;
        try{await screen.ExecuteScriptAsync("(()=>{const v=window.__lumaTheater?.v;if(v){"+command+"}})()");}catch{}
    }
    void Mode(int n){
        level=n;
        for(int i=0;i<3;i++){
            modes[i].Background=Ink(n==i?"#B6EDE3":"#303043");
            modes[i].Foreground=n==i?Brushes.Black:Brushes.White;
        }
        SampleFrame();
    }
    async void Cinema(bool localFile){
        if(screen!=null)return;
        try{
            if(!localFile&&(await CheckPrompt()||!site.IsVisible))return;
            if(localFile&&!home.IsVisible)return;
            if(scaleEffect==null&&RenderCapability.IsPixelShaderVersionSupported(3,0))
                scaleEffect=new Upscaler(Path.Combine(assets,"scale.ps"));
            theaterScript=File.ReadAllText(Path.Combine(assets,"theater.js"));
            if(fullScreen){status.Text=IlamaLanguage.T("全画面を解除してから高画質を選んでください");return;}
            CloseLinks();session++;screen=localFile?home:site;
            ShowPart(tabDeck,false);ShowPart(bar,false);ShowPart(transport,true);ShowPart(clickArea,true);
            modes[1].IsEnabled=modes[2].IsEnabled=scaleEffect!=null;
            firstFrame=true;
            Mode(scaleEffect==null?0:desired.sharp?2:1);
            sample.Start();
        }catch{EndCinema();MessageBox.Show(this,IlamaLanguage.T("高画質表示を初期化できませんでした。"));}
    }
    void EndCinema(){
        if(screen==null)return;
        var view=screen;screen=null;session++;sample.Stop();
        views.Effect=null;
        try{view.ExecuteScriptAsync("window.__lumaTheater?.exit()");}catch{}
        ShowPart(clickArea,false);ShowPart(transport,false);FullScreen(false);ShowPart(bar,site.IsVisible);PaintTabs();
        view.Focus();
    }
    async void SampleFrame(){
        if(screen==null||polling)return;
        int id=session,mode=level;polling=true;
        try{
            string video=screen==home?"document.querySelector('#offline[open] #movie')":primaryVideo;
            var data=await screen.ExecuteScriptAsync(theaterScript+"("+video+","+mode+")");
            if(id!=session||mode!=level)return;
            var f=json.Deserialize<FrameInfo>(data);
            if(f==null||f.width<1||f.height<1||f.dw<1||f.dh<1){
                bool localFile=screen==home;
                EndCinema();
                if(localFile)Post(new{note=IlamaLanguage.T("映像が表示されてからお試しください")});
                else status.Text=IlamaLanguage.T("全画面を解除し、映像の準備ができたらお試しください");
                return;
            }
            if(firstFrame){
                firstFrame=false;
                if(!desired.windowed&&f.dh<f.vh&&!fullScreen){
                    FullScreen(true);
                    return;
                }
            }
            if(mode!=0){
                scaleEffect.Size(f.x,f.y,f.width,f.height,f.dw,f.dh,f.w,f.h,mode==1?.23:.72);
                views.Effect=scaleEffect;
            }else views.Effect=null;
            if(floating&&!transport.IsMouseOver)ShowPart(transport,!f.playing||(DateTime.UtcNow-mouseAt).TotalSeconds<2.5);
            adjusting=true;
            timeline.Maximum=f.duration;
            if(!timeline.IsMouseCaptureWithin)timeline.Value=f.pos;
            if(!volume.IsMouseCaptureWithin)volume.Value=f.volume;
            playScreen.Content=f.playing?"Ⅱ":"▶";
            readout.Text=Clock((int)f.pos)+" / "+Clock((int)f.duration)+"   •   "+f.vh+"p → "+f.dh+"p"+(scaleEffect==null?IlamaLanguage.T("  標準のみ"):"");
            readout.ToolTip=IlamaLanguage.T("{0} × {1} → {2} × {3}　欠落 {4} / {5}",f.vw,f.vh,f.dw,f.dh,f.drops,f.frames);
        }catch{if(id==session){EndCinema();status.Text=IlamaLanguage.T("高画質表示を終了しました");}}
        finally{adjusting=false;polling=false;}
    }
}
