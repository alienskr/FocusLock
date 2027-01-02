using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Input;
using System.Windows.Threading;

namespace FocusLock {
 sealed class Shield : Window {
    public readonly IntPtr Handle;
    readonly Palette p=new Palette(true);
    readonly FoldMark mark=new FoldMark();
    readonly Surface header,footer;
    readonly TextBlock app,clock,timeLabel,profile;
    readonly Button permit,resume,dismiss,close;
    readonly Action back;
    string planName,modeName;
    long ready,shownAt;
    public bool Example;
    public Shield(Action onBack,Action onAllow){
        back=onBack;
        Title="FocusLock / 应用已锁定";WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;
        ShowInTaskbar=false;Background=FoldMark.Paper;Width=920;Height=600;WindowStartupLocation=WindowStartupLocation.Manual;
        var frame=new Grid{ClipToBounds=true,Background=FoldMark.Paper};
        frame.Children.Add(mark);
        header=new Surface(p,Double.NaN,44){VerticalAlignment=VerticalAlignment.Top,ClipToBounds=true};
        header.Put(new Path{Data=Geometry.Parse("M2 4H31L16.5 29Z"),Stroke=FoldMark.Ink,StrokeThickness=2},0,6);
        header.Put(new Path{Data=Geometry.Parse("M10 9H23L16.5 20Z"),Fill=Palette.Signal},0,6);
        header.T("FOCUSLOCK",44,10,121,17,FoldMark.Ink,true,false,true);
        app=header.T("",166,12,260,14,p.Muted,false,false,true);
        frame.Children.Add(header);
        // The close control stays active throughout the reveal, independent of the artwork.
        var corner=new Surface(p,46,44){HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Top};
        corner.Box(0,5,1,34,p.Line);
        close=corner.Btn("×",1,0,45,44,Hide,Brushes.Transparent,FoldMark.Ink,21,false);
        close.ToolTip="关闭锁定页";
        System.Windows.Automation.AutomationProperties.SetName(close,"关闭锁定页");
        frame.Children.Add(corner);
        footer=new Surface(p,Double.NaN,50){VerticalAlignment=VerticalAlignment.Bottom};
        timeLabel=footer.T("剩余专注时间",0,15,105,15,p.Muted,true);
        clock=footer.T("",108,5,130,26,FoldMark.Ink,true,false,true);
        profile=footer.T("",0,15,210,15,FoldMark.Ink,true);
        profile.TextAlignment=TextAlignment.Right;
        permit=footer.Btn("放行一次",0,0,180,48,onAllow);
        resume=footer.Btn("返回专注     →",0,0,180,48,back,FoldMark.Ink,FoldMark.Paper,16);
        System.Windows.Automation.AutomationProperties.SetName(resume,"返回专注");
        dismiss=footer.Btn("关闭",0,0,112,48,Hide,p.Chip,FoldMark.Ink,16);
        dismiss.ToolTip="仅关闭锁定页，专注和拦截继续";
        frame.Children.Add(footer);
        frame.SizeChanged+=delegate{LayoutControls();};
        Content=frame;
        KeyDown+=delegate(object sender,KeyEventArgs e){if(e.Key==Key.Escape)back();};
        Closing+=delegate(object sender,System.ComponentModel.CancelEventArgs e){if(!shutting){e.Cancel=true;Hide();}};
        // A foreground change from minimizing the covered window can arrive
        // while the lock closes. Let the transition finish before dismissing.
        Deactivated+=delegate{if(IsVisible&&Round.Now-shownAt>780)Hide();};
        Handle=new WindowInteropHelper(this).EnsureHandle();
    }
    void LayoutControls(){
        double w=ActualWidth,h=ActualHeight;
        if(w<=0||h<=0)return;
        bool soft=permit.Visibility==Visibility.Visible;
        double pad=Math.Min(68,Math.Max(12,w*.0325)),top=Math.Max(0,Math.Min(38,h*.032-3));
        header.Margin=new Thickness(pad,top,pad+56,0);
        app.Width=Math.Max(0,w-2*pad-225);
        ((Surface)close.Parent).Margin=new Thickness(0,top,pad,0);
        double span=Math.Max(1,w-2*pad);
        double group=180+12+112+(soft?180+12:0);
        bool stacked=span<group+260 && h>500;
        bool tiny=h<330;
        double height=stacked?100:48;
        bool hideStats=tiny||(!stacked&&span<group*.72+196);
        double room=stacked||hideStats?span:span-196;
        double scale=Math.Min(1,Math.Min(h/390,room/group));
        double x=(span-group*scale)/2;
        double available=stacked?span/2-4:x-10;
        bool compact=available<232;
        bool single=available<107;
        double bottom=Math.Max(4,Math.Min(60,h*.048));
        footer.Margin=new Thickness(pad,0,pad,bottom);
        footer.Height=height;
        double row=height-48*scale;
        foreach(var btn in new[]{permit,resume,dismiss}){
            if(btn.Visibility==Visibility.Collapsed)continue;
            var face=(Surface)btn.Content;
            btn.Width=face.Width*scale;
            btn.Height=48*scale;
            face.LayoutTransform=new ScaleTransform(scale,scale);
            Canvas.SetTop(btn,row);
            Canvas.SetLeft(btn,x);
            x+=btn.Width+12*scale;
        }
        profile.Visibility=hideStats?Visibility.Collapsed:Visibility.Visible;
        profile.Width=Math.Max(0,available);
        profile.FontSize=compact?13:15;
        bool split=available<180&&!stacked;
        profile.Text=planName+(split?"\n":"    /    ")+modeName;
        Canvas.SetLeft(profile,span-profile.Width);
        Canvas.SetTop(profile,split?5:stacked?12:15);
        timeLabel.Visibility=hideStats||(single&&clock.Text!="")?Visibility.Collapsed:Visibility.Visible;
        clock.Visibility=hideStats?Visibility.Collapsed:Visibility.Visible;
        timeLabel.Width=Math.Max(0,Math.Min(available,clock.Text==""?220:105));
        timeLabel.FontSize=compact?12:15;
        clock.Width=Math.Max(0,available-(compact?0:106));
        clock.FontSize=compact?20:26;
        Canvas.SetTop(timeLabel,compact&&!single?1:14);
        Canvas.SetLeft(clock,compact?0:106);
        Canvas.SetTop(clock,compact&&!single?17:compact?10:4);
    }
    bool shutting;
    public void Destroy(){shutting=true;Close();}
    public void Cover(Target target,Win.Rect bounds,Plan plan,Round round,bool simulated){
        Example=simulated;shownAt=Round.Now;
        app.Text="/    "+System.IO.Path.GetFileName(target.File)+(simulated?"    /    动画预览":"");
        mark.SetTitle(target.Name);
        planName=plan.Name;
        modeName=Dashboard.Modes[plan.Mode]+"模式";
        ready=Round.Now+15000;
        permit.Visibility=plan.Mode==0?Visibility.Visible:Visibility.Collapsed;
        UpdateTime(round);
        LayoutControls();
        mark.Start();
        if(SystemParameters.ClientAreaAnimation){
            var rise=new TranslateTransform();footer.RenderTransform=rise;
            Surface.Animate(rise,TranslateTransform.YProperty,8,0,265,665);
            var fade=new System.Windows.Media.Animation.DoubleAnimation(0,1,TimeSpan.FromMilliseconds(265)){
                BeginTime=TimeSpan.FromMilliseconds(665)};
            footer.Opacity=0;
            footer.BeginAnimation(OpacityProperty,fade);
        }else{
            footer.BeginAnimation(OpacityProperty,null);footer.Opacity=1;
            footer.RenderTransform=Transform.Identity;
        }
        int w=bounds.R-bounds.L,h=bounds.B-bounds.T;
        Win.SetWindowPos(Handle,new IntPtr(-1),bounds.L,bounds.T,w,h,0x10);
        if(!IsVisible)Show();
        Win.SetWindowPos(Handle,new IntPtr(-1),bounds.L,bounds.T,w,h,0x40);
        Activate();
        var check=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(850)};
        long stamp=shownAt;
        check.Tick+=delegate{
            check.Stop();
            if(stamp==shownAt&&IsVisible&&!IsActive)Win.SetWindowPos(Handle,new IntPtr(-2),0,0,0,0,0x13);
        };
        check.Start();
    }
    public void UpdateTime(Round r){
        timeLabel.Text=r==null?"动画预览 · 未开始专注":"剩余专注时间";
        clock.Text=r==null?"":Dashboard.Format(r.Left);
        int left=Math.Max(0,(int)Math.Ceiling((ready-Round.Now)/1000.0));
        permit.IsEnabled=left==0;
        ((TextBlock)((Surface)permit.Content).Children[1]).Text=left==0?"放行一次":"放行一次  ("+left+"s)";
    }
 }
}
