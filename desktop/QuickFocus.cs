using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Interop;
using Forms=System.Windows.Forms;

namespace FocusLock {
 partial class Dashboard {
    internal QuickWindow quick;
    // Only the preferred face and position survive a restart. Ignore the legacy FloatHidden flag.
    bool QuickEnabled=true;
    Action refreshQuickRow;
    int PreferredStyle {get{return state.FloatStyle>=1&&state.FloatStyle<=3?state.FloatStyle:1;}}
    internal void ChooseQuick(int style){
        QuickEnabled=style!=0;
        if(QuickEnabled&&state.FloatStyle!=style){state.FloatStyle=style;db.Save();}
        SyncQuick();
        if(refreshQuickRow!=null)refreshQuickRow();
    }
    void QuickSettingsRow(Surface panel){
        panel.T("桌面悬浮窗",26,165,145,16,p.Ink,true);
        var style=panel.T("",26,192,168,13,p.Muted);
        panel.Btn("样式自定义",212,168,137,42,QuickStyles,p.Ink,p.Panel);
        var face=new Surface(p,126,42,Brushes.Transparent);
        var caption=face.T("",1,11,64,13,p.Ink,true,true);
        var track=face.Sub(78,8,48,26,p.Chip);
        var fill=track.Box(0,0,48,26,Palette.Signal);
        var sweep=new ScaleTransform();fill.RenderTransform=sweep;
        var thumb=track.Box(3,3,20,20,p.Panel);
        var shift=new TranslateTransform();thumb.RenderTransform=shift;
        var button=panel.Hot(face,364,168,"桌面悬浮窗",delegate{ChooseQuick(QuickEnabled?0:PreferredStyle);});
        button.ToolTip="只影响本次运行，下次启动自动显示";
        button.MouseEnter+=delegate{face.Background=p.Paper;};
        button.MouseLeave+=delegate{face.Background=Brushes.Transparent;};
        bool first=true;
        refreshQuickRow=delegate{
            style.Text=QuickFace.Names[PreferredStyle];
            caption.Text=QuickEnabled?"已显示":"已隐藏";
            AutomationProperties.SetItemStatus(button,caption.Text);
            thumb.Fill=QuickEnabled?Palette.Black:p.Panel;
            double x=QuickEnabled?22:0,k=QuickEnabled?1:0;
            if(first){shift.X=x;sweep.ScaleX=k;first=false;}
            else{
                Surface.Animate(shift,TranslateTransform.XProperty,shift.X,x,170);
                Surface.Animate(sweep,ScaleTransform.ScaleXProperty,sweep.ScaleX,k,170);
            }
        };
        refreshQuickRow();
    }
    void QuickStyles(){
        var panel=Popup("APPEARANCE","样式自定义",414,742);
        int choice=PreferredStyle;
        bool live=Active!=null;
        panel.T("悬浮窗预览",444,36,95,13,p.Muted,true);
        var selector=panel.Sub(536,25,180,38);
        var options=panel.Sub(26,91,690,206);
        var buttons=new Button[3];
        var headers=new Surface[3];
        var faces=new QuickFace[3];
        string[] captions={"常驻显示方案和时间","外圈显示专注进度","吸附屏幕边缘，悬停展开"};
        string[] sizes={"166 × 48","88 × 88","36 × 68"};
        Action<int> pick=style=>{
            choice=style;
            for(int i=0;i<3;i++){
                bool selected=i+1==choice;
                if(selected&&headers[i].Visibility!=Visibility.Visible)Surface.Reveal(headers[i],222,42,225);
                headers[i].Visibility=selected?Visibility.Visible:Visibility.Hidden;
                AutomationProperties.SetItemStatus(buttons[i],selected?"已选中":"未选中");
            }
        };
        for(int i=0;i<3;i++){
            int n=i;
            var tile=new Surface(p,222,206,p.Paper){Clip=Surface.Cut(222,206,0,13)};
            tile.Box(0,0,222,42,p.Chip);
            tile.T(QuickFace.Names[i+1],15,10,160,15,p.Ink,true);
            var selected=headers[i]=tile.Sub(0,0,222,42,Palette.Signal);
            selected.T(QuickFace.Names[i+1],15,10,160,15,Palette.Black,true);
            MarkCheck(selected);
            var scene=tile.Sub(0,42,222,111);
            scene.ClipToBounds=true;
            scene.Put(new Image{Source=Art.Contours(p.Ink),Width=460,Height=346,Opacity=.056},-85-i*34,-154);
            tile.Box(14,153,194,1,p.Line);
            tile.T(captions[i],7,160,208,13,p.Ink,true,true);
            tile.T(sizes[i],7,180,208,11,p.Muted,false,true,true);
            var b=buttons[i]=options.Hot(tile,i*234,0,QuickFace.Names[i+1],delegate{pick(n+1);});
            Action highlight=delegate{faces[n].Hover(b.IsMouseOver||b.IsKeyboardFocused);};
            b.MouseEnter+=delegate{highlight();};b.MouseLeave+=delegate{highlight();};
            b.GotKeyboardFocus+=delegate{highlight();};b.LostKeyboardFocus+=delegate{highlight();};
        }
        // Only the examples change until the user applies a style.
        Action show=null;
        show=delegate{
            selector.Children.Clear();
            for(int i=0;i<2;i++){
                bool active=i==1,chosen=live==active;
                selector.Btn(active?"计时中":"待启动",i*90,0,90,38,delegate{
                    if(active!=live){live=active;show();}
                },chosen?p.Ink:p.Chip,chosen?p.Panel:p.Ink,13,false);
            }
            int total=Current.Minutes*60;
            int remaining=live?total*2/3:total;
            if(live&&Active!=null){
                total=(int)((Active.End-Active.Start)/1000);
                remaining=Active.Left;
            }
            for(int i=0;i<3;i++){
                var tile=(Surface)buttons[i].Content;
                if(faces[i]!=null)tile.Children.Remove(faces[i]);
                var face=faces[i]=new QuickFace(i+1,Current.Name,remaining,live,1-remaining/(double)Math.Max(1,total));
                tile.Put(face,i==2?222-face.Width:(222-face.Width)/2,42+Math.Floor((111-face.Height)/2));
                if(buttons[i].IsMouseOver||buttons[i].IsKeyboardFocused)face.Hover(true,false);
            }
        };
        pick(choice);show();
        panel.T("单击播放键开始专注，双击其他区域打开主窗口。拖动调整位置，右键临时隐藏。",26,316,675,13,p.Muted);
        panel.Btn("取消",474,350,88,40,Dismiss);
        panel.Btn(QuickEnabled?"应用样式":"应用并显示",570,350,146,40,delegate{
            ChooseQuick(choice);Dismiss();
        },p.Ink,p.Panel);
    }
    static void MarkCheck(Surface header){
        header.Put(new Path{Data=Geometry.Parse("M0 6L5 11L16 0"),Stroke=Palette.Black,StrokeThickness=2.5},189,15);
    }
    internal void QuickClick(){
        if(Active!=null||overlay!=null){
            if(overlay==null){page=0;Draw(false);}
            Restore();return;
        }
        Start(false);
    }
    void SyncQuick(){
        if(closed||startup!=null)return;
        if(!QuickEnabled){
            if(quick!=null){quick.Destroy();quick=null;}
            return;
        }
        if(quick==null)quick=new QuickWindow(QuickClick,Restore,delegate{ChooseQuick(0);},
            (x,y)=>{state.FloatX=x;state.FloatY=y;db.Save();});
        int left=Active==null?Current.Minutes*60:Active.Left;
        double progress=Active==null?0:1-left*1000.0/Math.Max(1,Active.End-Active.Start);
        quick.Sync(PreferredStyle,Current.Name,left,Active!=null,progress,state.FloatX,state.FloatY,shield.IsVisible);
    }
 }
 // The preview and the desktop use these same faces at 1:1 logical size.
 enum QuickHit {Outside,Body,Action}
 sealed class QuickFace : Surface {
    public static readonly string[] Names={"本次隐藏","A   快捷条","B   计时盘","C   贴边签"};
    static readonly Brush Ink=Palette.Black, Yellow=Palette.Signal, White=Brushes.White;
    static readonly Brush Grey=Palette.ColorOf("BFBFBA"),Line=Palette.ColorOf("545452");
    const string Play="M0 0 L13 8 L0 16Z";
    const string Lock="M3 8V5A5 5 0 0 1 13 5V8H11V5A3 3 0 0 0 5 5V8Z M0 7H16V16L14 18H0Z M7 11H9V15H7Z";
    const string Logo="M0 0H25L20 6H6V11L9 8H19L15 14H6V20L0 26Z M8 16H15L8 24Z";
    readonly int kind;
    readonly bool live;
    readonly string plan;
    TextBlock clock,minutes;
    Rectangle bar;
    Path arc;
    TranslateTransform slide;
    ScaleTransform wipe;
    Surface action;
    public bool OnLeft {get;private set;}
    public QuickFace(int style,string name,int seconds,bool active,double progress,bool left=false)
        :base(new Palette(true),style==1?166:style==2?88:174,style==1?48:style==2?88:68){
        kind=style;plan=name;live=active;OnLeft=left;
        if(kind==1)Strip();else if(kind==2)DialFace();else Edge();
        action.Cursor=Cursors.Hand;
        action.MouseEnter+=delegate{Highlight(true);};
        action.MouseLeave+=delegate{Highlight(false);};
        Update(seconds,progress);
    }
    internal QuickHit Hit(Point point){
        // Hit-test the rendered face so the cut corners, moving drawer and overlying flag all count.
        var hit=InputHitTest(point) as DependencyObject;
        if(hit==null)return QuickHit.Outside;
        return hit==action||action.IsAncestorOf(hit)?QuickHit.Action:QuickHit.Body;
    }
    static Path Mark(Surface s,string geometry,double x,double y,Brush brush,double scale=1){
        return s.Put(new Path{Fill=brush,Data=Geometry.Parse(geometry),RenderTransform=new ScaleTransform(scale,scale)},x,y);
    }
    void Strip(){
        Background=Ink;Clip=Cut(Width,Height,0,11);
        for(int i=0;i<6;i++)Box(9+i%2*5,18+i/2*5,2,2,Grey);
        Box(25,10,1,28,Line);
        T(plan,37,3,79,11,Grey,true);
        clock=T("",36,16,83,20,White,true,false,true);
        action=Sub(119,4,43,40,live?Palette.ColorOf("30302E"):Yellow);
        action.Clip=Cut(43,40,0,9);
        var highlight=action.Box(0,0,43,40,live?Line:White);
        wipe=new ScaleTransform(0,1);highlight.RenderTransform=wipe;
        Mark(action,live?Lock:Play,live?13:16,live?10:12,live?Yellow:Ink);
        if(live){Box(0,45,151,3,Line);bar=Box(0,45,0,3,Yellow);}
    }
    static Point Radial(double radius,double degree){
        double a=degree*Math.PI/180;
        return new Point(44+radius*Math.Sin(a),44-radius*Math.Cos(a));
    }
    static Geometry Sweep(double start,double length){
        var g=new StreamGeometry();
        using(var c=g.Open()){
            c.BeginFigure(Radial(39,start),false,false);
            c.ArcTo(Radial(39,start+length),new Size(39,39),0,length>180,SweepDirection.Clockwise,true,false);
        }
        g.Freeze();return g;
    }
    void DialFace(){
        Put(new Ellipse{Width=88,Height=88,Fill=Ink,Stroke=Grey,StrokeThickness=1},0,0);
        for(int i=0;i<6;i++){
            Put(new Path{Data=Sweep(i*60-28,56),Stroke=!live&&i==0?Yellow:Line,StrokeThickness=4},0,0);
        }
        arc=Put(new Path{Stroke=Yellow,StrokeThickness=4},0,0);
        for(int i=0;i<48;i++){
            Point a=Radial(35,i*7.5),b=Radial(i%4==0?31:33,i*7.5);
            Put(new Line{X1=a.X,Y1=a.Y,X2=b.X,Y2=b.Y,Stroke=i%4==0?White:Grey,StrokeThickness=.85},0,0);
        }
        action=Sub(32,22,24,19,Yellow);action.Clip=Cut(24,19,0,4);
        wipe=new ScaleTransform(0,1);action.Box(0,0,24,19,White).RenderTransform=wipe;
        Mark(action,live?Lock:Play,live?6.6:8,3,Ink,live?.68:.8);
        clock=T("",8,42,72,15,White,true,true,true);
    }
    void Edge(){
        ClipToBounds=true;
        var drawer=Sub(OnLeft?35:1,6,138,56,Ink);
        drawer.Clip=Cut(138,56,OnLeft?0:2,10);
        var paper=drawer.Sub(1,1,136,54,White);
        paper.Clip=Cut(136,54,OnLeft?0:2,9);
        paper.T(plan,13,5,90,12,Ink,true);
        clock=paper.T("",12,19,93,22,Ink,true,false,true);
        action=paper.Sub(98,10,28,32,Brushes.Transparent);
        action.Clip=Cut(28,32,0,6);
        wipe=new ScaleTransform(0,1);action.Box(0,0,28,32,Yellow).RenderTransform=wipe;
        Mark(action,live?Lock:Play,live?4:7,8,Ink);
        slide=new TranslateTransform(OnLeft?-138:138,0);
        drawer.RenderTransform=slide;
        var flag=Sub(OnLeft?0:138,0,36,68,Ink);
        flag.Clip=Cut(36,68,OnLeft?0:2,10);
        var badge=flag.Sub(0,0,36,37,Yellow);
        badge.Clip=Cut(36,37,OnLeft?0:2,8);
        Mark(badge,Logo,7,7,Ink,.88);
        if(live){
            minutes=flag.T("",1,37,34,13,White,true,true,true);
            flag.T("MIN",1,53,34,7,Grey,true,true,true);
        }else{
            Mark(flag,OnLeft?"M0 0L8 7L0 14H4L12 7L4 0Z":"M12 0L4 7L12 14H8L0 7L8 0Z",12,44,White);
        }
    }
    void Highlight(bool on){
        Animate(wipe,ScaleTransform.ScaleXProperty,wipe.ScaleX,on?1:0,on?195:140);
    }
    public void Hover(bool on,bool animate=true){
        Expand(on,animate);
        Highlight(on);
    }
    public void Expand(bool on,bool animate=true){
        if(slide!=null){
            double x=on?0:OnLeft?-138:138;
            if(animate)Animate(slide,TranslateTransform.XProperty,slide.X,x,on?255:165);
            else {slide.BeginAnimation(TranslateTransform.XProperty,null);slide.X=x;}
        }
    }
    public void Update(int seconds,double progress){
        string t=Dashboard.Format(seconds);
        if(clock.Text!=t){
            clock.FontSize=(kind==1?20:kind==2?15:22)*(t.Length>5?.84:1);
            clock.Text=t;
            if(minutes!=null)minutes.Text=((seconds+59)/60).ToString();
        }
        if(bar!=null)bar.Width=151*progress;
        if(arc!=null&&live)arc.Data=progress>0?Sweep(0,359.99*progress):null;
    }
 }

 sealed class QuickWindow : Window {
    readonly Action invoke,open,hide;
    readonly Action<int,int> moved;
    readonly IntPtr handle;
    QuickFace face;
    int kind,seconds;
    string name;
    double ratio;
    bool running,dragging,pressed,disposed;
    System.Drawing.Point down;
    Win.Rect original;
    QuickHit origin;
    bool bodyClicked,second;
    internal void BeginClick(Point point,int count){
        origin=face.Hit(point);
        second=count==2&&bodyClicked;
        bodyClicked=false;
        if(count!=1&&!second)origin=QuickHit.Outside;
    }
    internal void EndClick(Point point,bool dragged){
        var start=origin;
        origin=QuickHit.Outside;
        if(dragged||start==QuickHit.Outside||start!=face.Hit(point))return;
        if(start==QuickHit.Body){
            if(second)open();else bodyClicked=true;
        }else if(!second)invoke();
    }
    public QuickWindow(Action click,Action restore,Action dismiss,Action<int,int> save){
        invoke=click;open=restore;hide=dismiss;moved=save;
        Title="FocusLock / 悬浮窗";
        WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;
        ShowInTaskbar=false;ShowActivated=false;Topmost=true;AllowsTransparency=true;
        Background=Brushes.Transparent;WindowStartupLocation=WindowStartupLocation.Manual;
        handle=new WindowInteropHelper(this).EnsureHandle();
        MouseEnter+=delegate{if(face!=null)face.Expand(true);};
        MouseLeave+=delegate{if(face!=null)face.Expand(false);};
        MouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e){
            BeginClick(e.GetPosition(face),e.ClickCount);
            down=Forms.Cursor.Position;Win.GetWindowRect(handle,out original);
            dragging=false;pressed=CaptureMouse();e.Handled=true;
        };
        MouseMove+=delegate(object sender,MouseEventArgs e){
            if(!pressed||e.LeftButton!=MouseButtonState.Pressed)return;
            var cursor=Forms.Cursor.Position;
            int dx=cursor.X-down.X,dy=cursor.Y-down.Y;
            if(!dragging&&Math.Abs(dx)+Math.Abs(dy)<6)return;
            dragging=true;Cursor=Cursors.SizeAll;ForceCursor=true;
            var area=Forms.Screen.FromPoint(cursor).WorkingArea;
            bool left=cursor.X<area.Left+area.Width/2;
            if(kind==3&&left!=face.OnLeft)Paint(left);
            Place(area,original.L+dx,original.T+dy,left);
        };
        MouseLeftButtonUp+=delegate(object sender,MouseButtonEventArgs e){
            if(!pressed)return;
            bool wasDrag=dragging;
            var point=e.GetPosition(face);
            ReleaseMouseCapture();
            if(wasDrag){
                Win.Rect r;Win.GetWindowRect(handle,out r);
                moved(kind==3?(face.OnLeft?r.L:r.R-1):(r.L+r.R)/2,(r.T+r.B)/2);
            }
            EndClick(point,wasDrag);
            e.Handled=true;
        };
        LostMouseCapture+=delegate{pressed=dragging=false;ForceCursor=false;Cursor=null;};
        MouseRightButtonUp+=delegate{hide();};
        KeyDown+=delegate(object sender,KeyEventArgs e){
            if(e.Key==Key.Escape)hide();
            else if(!e.IsRepeat&&(e.Key==Key.Enter||e.Key==Key.Space))invoke();
        };
        Closing+=delegate(object sender,System.ComponentModel.CancelEventArgs e){
            if(disposed)return;
            e.Cancel=true;
            // Alt+F4 must finish its Closing event before the owner can destroy us.
            Dispatcher.BeginInvoke(new Action(delegate{if(!disposed)hide();}));
        };
    }
    void Paint(bool left){
        origin=QuickHit.Outside;bodyClicked=false;
        face=new QuickFace(kind,name,seconds,running,ratio,left);
        Width=face.Width;Height=face.Height;Content=face;
        if(IsMouseOver)face.Expand(true,false);
        AutomationProperties.SetName(this,(running?"查看专注 ":"开始专注 ")+name);
    }
    void Place(System.Drawing.Rectangle area,int x,int y,bool left){
        var scale=PresentationSource.FromVisual(this).CompositionTarget.TransformToDevice;
        int w=(int)Math.Round(Width*scale.M11),h=(int)Math.Round(Height*scale.M22);
        x=kind==3?(left?area.Left:area.Right-w):Math.Max(area.Left,Math.Min(x,area.Right-w));
        y=Math.Max(area.Top,Math.Min(y,area.Bottom-h));
        Win.SetWindowPos(handle,IntPtr.Zero,x,y,0,0,0x15);
    }
    public void Sync(int style,string title,int remaining,bool active,double progress,int? x,int? y,bool suppress){
        seconds=remaining;ratio=Math.Max(0,Math.Min(1,progress));
        if(suppress||style<1||style>3){if(IsVisible)Hide();return;}
        bool reset=kind!=style||!IsVisible;
        var screen=x.HasValue&&y.HasValue?Forms.Screen.FromPoint(new System.Drawing.Point(x.Value,y.Value)):Forms.Screen.PrimaryScreen;
        var area=screen.WorkingArea;
        bool left=x.HasValue&&x.Value<area.Left+area.Width/2;
        if(reset||running!=active||title!=name){
            kind=style;name=title;running=active;
            Paint(reset?left:face.OnLeft);
        }else face.Update(seconds,ratio);
        if(reset){
            Left=SystemParameters.WorkArea.Right-Width-28;Top=SystemParameters.WorkArea.Height*.38;
            Show();
            var scale=PresentationSource.FromVisual(this).CompositionTarget.TransformToDevice;
            int w=(int)(Width*scale.M11),h=(int)(Height*scale.M22);
            Place(area,x.HasValue?x.Value-w/2:area.Right-w-28,y.HasValue?y.Value-h/2:area.Top+(int)(area.Height*.38),left);
        }
    }
    public void Destroy(){disposed=true;Close();}
 }
}
