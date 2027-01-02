using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace FocusLock {
 // Standalone visual sampler. It never creates a Store, Dashboard or Watch.
 sealed class FloatPreview : Window {
    Surface canvas;
    QuickWindow quick;
    int selected,minutes=45;
    int? x,y;
    long end;
    bool dark;
    readonly DispatcherTimer timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(250)};
    string Plan {get{return minutes==45?"深度学习":minutes==25?"自由阅读":"编程开发";}}
    public static int Run(){
        var app=new Application{ShutdownMode=ShutdownMode.OnMainWindowClose};
        var preview=new FloatPreview();app.MainWindow=preview;
        if(Array.IndexOf(Environment.GetCommandLineArgs(),"--snapshot")>=0){
            try{
                preview.Save("float-light");
                preview.dark=true;preview.Draw();preview.Save("float-dark");
                return 0;
            }catch(Exception ex){File.WriteAllText("float-error.txt",ex.ToString());return 1;}
        }
        return app.Run(preview);
    }
    FloatPreview(){
        Title="FocusLock   /   悬浮窗预览";
        WindowStartupLocation=WindowStartupLocation.CenterScreen;
        Width=Math.Min(1040,SystemParameters.WorkArea.Width*.9);
        Height=Math.Min(655,SystemParameters.WorkArea.Height*.9);
        MinWidth=600;MinHeight=395;
        timer.Tick+=delegate{if(end>0){if(end<=Round.Now)end=0;Refresh();}};
        Closed+=delegate{timer.Stop();if(quick!=null)quick.Destroy();};
        Draw();
    }
    void Save(string name){
        canvas.Measure(new Size(1024,610));canvas.Arrange(new Rect(0,0,1024,610));canvas.UpdateLayout();
        var bitmap=new RenderTargetBitmap(1536,915,144,144,PixelFormats.Pbgra32);
        bitmap.Render(canvas);
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));
        using(var stream=File.Create(name+".png"))png.Save(stream);
    }
    void Refresh(){
        if(quick==null)return;
        int left=end==0?minutes*60:Math.Max(0,(int)Math.Ceiling((end-Round.Now)/1000.0));
        quick.Sync(selected,Plan,left,end>0,1-left/(minutes*60.0),x,y,false);
    }
    void Choose(int style){
        if(selected==style)style=0;
        selected=style;
        if(style==0){
            timer.Stop();end=0;
            if(quick!=null){quick.Destroy();quick=null;}
        }else{
            if(quick==null)quick=new QuickWindow(delegate{
                end=end==0?Round.Now+minutes*60000L:0;
                Refresh();
            },delegate{
                if(WindowState==WindowState.Minimized)WindowState=WindowState.Normal;
                Activate();
            },delegate{Choose(0);},(a,b)=>{x=a;y=b;});
            Refresh();timer.Start();
        }
        Draw();
    }
    void Draw(){
        var p=new Palette(dark);
        var s=canvas=new Surface(p,1024,610,p.Paper){ClipToBounds=true};
        Background=p.Paper;
        var head=s.Sub(0,0,1024,59,Palette.Black);
        var logo=head.Sub(29,14,31,31,Palette.Signal);logo.Clip=Surface.Cut(31,31,0,7);
        logo.Put(new System.Windows.Shapes.Path{Fill=Palette.Black,Data=Geometry.Parse("M5 4H28L24 10H11V14L14 12H23L19 18H11V23L5 28Z M13 20H19L13 27Z")},0,0);
        head.T("FOCUSLOCK",70,16,154,18,Brushes.White,true,false,true);
        head.T("/    桌面预览",211,20,148,13,Palette.White,true);
        head.T("模拟时长",532,20,78,13,Palette.White,true);
        int col=0;
        foreach(int t in new[]{25,45,60}){
            int value=t;bool chosen=minutes==t;
            head.Btn(t+" MIN",610+col++*86,13,82,33,delegate{minutes=value;end=0;Refresh();Draw();},
                chosen?Palette.Signal:Palette.ColorOf("333332"),chosen?Palette.Black:Palette.White,12);
        }
        head.Box(885,17,1,25,Palette.ColorOf("575756"));
        head.Btn(dark?"浅色背景":"深色背景",902,13,97,33,delegate{dark=!dark;Draw();},Palette.Black,Brushes.White,13);
        s.Title("FLOATING WINDOW","悬浮窗样式",30,82);
        s.Stripe(178,110,347,9,p.Ink);
        s.T("选择一款放到桌面试用。预览只模拟计时，不会拦截应用。",575,101,429,14,p.Muted);
        var stage=s.Sub(30,151,964,304,dark?Palette.ColorOf("30302E"):Palette.ColorOf("E5E5E1"));
        stage.ClipToBounds=true;
        stage.Put(new Image{Source=Art.Contours(p.Ink),Width=740,Height=535,Opacity=dark?.052:.063},-35,-175);
        stage.Icon("land",0,100,964,204,p.Ink).Opacity=dark?.24:.27;
        stage.Box(0,0,964,2,p.Ink);
        stage.Box(0,69,964,1,p.Ink).Opacity=.2;
        stage.Box(0,186,964,1,p.Ink).Opacity=.21;
        stage.T("待启动",20,117,82,14,p.Ink,true);
        stage.T("计时中",20,235,82,14,p.Ink,true);
        var labels=new[]{"快捷条","计时盘","贴边签"};
        var captions=new[]{"方案、时间和启动键并排常驻","沿用专注台刻度，外圈显示进度","左右吸附，鼠标悬停时展开"};
        var sizes=new[]{"166 × 48","88 × 88","36 × 68"};
        int total=minutes*60,remaining=total*2/3-2;
        for(int i=0;i<3;i++){
            int style=i+1,baseX=94+i*290,mid=baseX+145;
            stage.Box(baseX,0,1,304,p.Ink).Opacity=.19;
            var tag=stage.Sub(baseX+24,21,27,27,selected==style?Palette.Signal:p.Ink);
            tag.T("ABC"[i].ToString(),0,2,27,16,selected==style?Palette.Black:p.Panel,true,true,true);
            stage.T(labels[i],baseX+62,20,98,19,p.Ink,true);
            stage.T(sizes[i],baseX+178,25,95,12,p.Muted,true,true,true);
            for(int j=0;j<2;j++){
                bool active=j==1;
                var face=new QuickFace(style,Plan,active?remaining:total,active,1-remaining/(double)total);
                if(style==3&&active)face.Hover(true,false);
                double xx=style==3?stage.Width-face.Width:mid-face.Width/2;
                double yy=(active?245:128)-face.Height/2;
                var button=stage.Hot(face,xx,yy,"试用"+labels[i],delegate{Choose(style);});
                if(style!=3||!active){
                    button.MouseEnter+=delegate{face.Hover(true);};
                    button.MouseLeave+=delegate{face.Hover(false);};
                }
            }
            s.T(captions[i],baseX+30,469,290,13,p.Muted,false,true);
            bool current=selected==style;
            s.Btn(current?"收起悬浮窗":"试用  "+("ABC"[i])+"     →",mid+30-87,501,174,41,delegate{Choose(style);},
                current?Palette.Signal:p.Ink,current?Palette.Black:p.Panel,14);
        }
        s.Box(30,562,964,1,p.Line);
        s.T("桌面操作",31,578,91,13,p.Ink,true);
        s.T("单击播放键模拟，点击锁复位   /   双击其他区域打开预览   /   右键隐藏",131,578,577,13,p.Muted);
        s.T(selected==0?"尚未启用悬浮窗":"正在试用   /   "+QuickFace.Names[selected],792,578,201,13,p.Ink,true).TextAlignment=TextAlignment.Right;
        Content=new Viewbox{Child=s};
    }
 }
}
