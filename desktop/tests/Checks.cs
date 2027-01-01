using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using System.Windows.Input;
using System.Threading;
using System.Windows.Interop;
namespace FocusLock {
 static class Checks {
    static string folder=AppDomain.CurrentDomain.BaseDirectory;
    static string log=Path.Combine(folder,"results.txt");
    static void Info(string message){File.AppendAllText(log,message+Environment.NewLine);}
    static void Assert(bool value,string message){
        if(!value)throw new Exception(message);
        Info("PASS "+message);
    }
    static void Pump(int ms){
        var f=new DispatcherFrame();var t=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(ms)};
        t.Tick+=delegate{t.Stop();f.Continue=false;};t.Start();Dispatcher.PushFrame(f);
    }
    static void Snapshot(FrameworkElement elt,string name,int w,int h){
        elt.Measure(new Size(w,h));elt.Arrange(new Rect(0,0,w,h));elt.UpdateLayout();
        var bmp=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
        var visual=new DrawingVisual();
        using(DrawingContext dc=visual.RenderOpen()){
            dc.DrawRectangle(new VisualBrush(elt){Stretch=Stretch.Fill,ViewboxUnits=BrushMappingMode.Absolute,Viewbox=new Rect(0,0,w,h)},null,new Rect(0,0,w,h));
        }
        bmp.Render(visual);
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bmp));
        using(var output=File.Create(Path.Combine(folder,name+".png")))encoder.Save(output);
    }
    static IEnumerable<T> Find<T>(DependencyObject parent) where T:DependencyObject{
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(parent);i++){
            var child=VisualTreeHelper.GetChild(parent,i);if(child is T)yield return (T)child;
            foreach(var item in Find<T>(child))yield return item;
        }
    }
    static void Click(Window main,string key){
        var b=Find<Button>(main).First(x=>AutomationProperties.GetName(x)==key);
        b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Pump(380);
    }
    static void Shot(Dashboard main,string name){
        var root=(Grid)main.Content;var screen=(Surface)((Viewbox)root.Children[0]).Child;
        Snapshot(screen,name,1280,800);
    }
    static void CompareTitles(){
        // Crop the lettering from the same 660 x 746 logical window for each name.
        var names=new[]{"QQ","微信","哔哩哔哩","Steam","微信PC版","Visual Studio Code"};
        var rows=new StackPanel{Width=556,Background=FoldMark.Paper};
        foreach(string name in names){
            var mark=new FoldMark();
            mark.SetTitle(name);
            var row=new Canvas{Width=556,Height=87,ClipToBounds=true};
            mark.Width=660;mark.Height=746;
            Canvas.SetLeft(mark,-52);Canvas.SetTop(mark,-349);
            row.Children.Add(mark);
            rows.Children.Add(row);
        }
        Snapshot(rows,"fold-titles",556,87*names.Length);
        // Find the final word from the right edge, skipping the gray lines and yellow arrows.
        // A one-pixel difference is expected at fractional positions.
        using(var bmp=new System.Drawing.Bitmap(Path.Combine(folder,"fold-titles.png"))){
            var spans=new List<int>();
            for(int i=0;i<names.Length;i++){
                int right=-1,left=-1,top=62,bottom=0;
                for(int x=555;x>=0;x--){
                    bool white=false;
                    for(int y=3;y<62;y++){
                        if(bmp.GetPixel(x,i*87+y).B>165){
                            white=true;top=Math.Min(top,y);bottom=Math.Max(bottom,y);
                        }
                    }
                    if(white){if(right<0)right=x;left=x;}
                    else if(left>=0&&left-x>=11)break;
                }
                spans.Add(right-left+1);
                if(bottom-top+1<48||bottom-top+1>51)throw new Exception("unexpected status height for "+names[i]);
            }
            Info("Status widths: "+String.Join(", ",spans));
            Assert(spans.Min()>=166 && spans.Max()<=170 && spans.Max()-spans.Min()<=1,"stable wide status glyphs across app names");
        }
    }
    static void CheckRails(Dashboard main,Store db){
        int planCount=db.Data.Plans.Count,appCount=db.Data.Apps.Count;
        Assert(Find<ScrollViewer>(main).All(v=>v.ComputedVerticalScrollBarVisibility!=Visibility.Visible),"rails hidden on short lists");
        for(int i=0;i<5;i++){
            db.Data.Plans.Add(new Plan("方案 "+(i+4),30,1,new string[0]));
            db.Data.Apps.Add(new Target("应用 "+(i+6),"Sample"+i+".exe"));
        }
        for(int i=0;i<10;i++)db.History.Add(new Round{Name="深度学习",Start=Round.Now-60000,End=Round.Now,Done=true});
        foreach(bool dark in new[]{false,true}){
            db.Data.Dark=dark;main.Draw(false);Pump(160);
            var viewers=Find<ScrollViewer>(main).ToArray();
            Assert(viewers.Length==2 && viewers.All(v=>v.ScrollableHeight>0),"both dashboard lists overflow");
            var plans=viewers.First(v=>v.Height==186);
            var bar=Find<ScrollBar>(plans).Single(s=>s.IsVisible);
            var track=Find<Track>(bar).Single();
            Assert(bar.ActualWidth>=16 && track.Thumb.ActualWidth==bar.ActualWidth && track.Thumb.ActualHeight>60,"native track and wide hit area");
            var body=Find<Border>(track.Thumb).Single();
            Assert(body.ActualWidth==6 && body.Background==Application.Current.Resources["RailThumb"],"six pixel themed thumb");
            var panel=(Surface)plans.Parent;
            Snapshot(panel,dark?"rail-dark":"rail-light",342,286);
            track.Thumb.RaiseEvent(new DragStartedEventArgs(0,0){RoutedEvent=Thumb.DragStartedEvent});
            track.Thumb.RaiseEvent(new DragDeltaEventArgs(0,20){RoutedEvent=Thumb.DragDeltaEvent});
            track.Thumb.RaiseEvent(new DragCompletedEventArgs(0,20,false){RoutedEvent=Thumb.DragCompletedEvent});
            Pump(130);
            Assert(plans.VerticalOffset>0 && plans.VerticalOffset<plans.ViewportHeight,"thumb drag scrolls the list");
            double startOffset=plans.VerticalOffset;
            ((RoutedCommand)track.IncreaseRepeatButton.Command).Execute(null,track.IncreaseRepeatButton);Pump(130);
            Assert(plans.VerticalOffset>startOffset,"page down on track");
            plans.ScrollToBottom();Pump(130);
            Assert(Math.Abs(plans.VerticalOffset-plans.ScrollableHeight)<1,"scroll to end");
            Snapshot(panel,dark?"rail-dark-end":"rail-light-end",342,286);
            plans.RaiseEvent(new MouseWheelEventArgs(Mouse.PrimaryDevice,0,120){RoutedEvent=Mouse.MouseWheelEvent});
            Pump(130);
            Assert(plans.VerticalOffset<plans.ScrollableHeight,"wheel scrolls upward from end");
        }
        main.PreviewPicker();Pump(500);
        var style=Application.Current.Resources[typeof(ScrollBar)];
        Assert(Find<ScrollBar>(main).Count(s=>s.IsVisible&&s.Style==style)==3,"picker uses themed scrollbar");
        Click(main,"取消");
        Click(main,"限制清单");
        Assert(Find<ScrollBar>(main).Any(s=>s.IsVisible&&s.Style==style),"app manager uses themed scrollbar");
        Click(main,"专注记录");
        Assert(Find<ScrollBar>(main).Any(s=>s.IsVisible&&s.Style==style),"history uses themed scrollbar");
        db.History.Clear();
        db.Data.Plans.RemoveRange(planCount,5);
        db.Data.Apps.RemoveRange(appCount,5);
        db.Data.Dark=false;main.page=0;main.Draw(false);Pump(160);
    }
    static Process sample;
    public static int Run(){
        File.WriteAllText(log,"");
        var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        app.DispatcherUnhandledException+=delegate(object o,DispatcherUnhandledExceptionEventArgs e){Info("ERROR "+e.Exception);e.Handled=true;Environment.Exit(3);};
        string dbFolder=Path.Combine(folder,"db-"+Guid.NewGuid().ToString("N"));
        try{
            CompareTitles();
            if(Environment.GetCommandLineArgs().Contains("--titles"))return 0;
            using(var db=new Store(dbFolder)){
                var main=new Dashboard(db,true);
                app.MainWindow=main;main.ShowActivated=false;
                main.Left=-12000;main.Top=-12000;main.WindowStartupLocation=WindowStartupLocation.Manual;
                main.ShowInTaskbar=false;main.Show();Pump(760);
                CheckRails(main,db);
                if(Environment.GetCommandLineArgs().Contains("--rails")){main.Cleanup();main.Close();return 0;}
                Shot(main,"console");
                var lightPin=Find<System.Windows.Shapes.Rectangle>(Find<Dial>(main).First()).Single(x=>x.Width==8&&x.Height==8);
                Assert(lightPin.Fill==Palette.Signal,"dark sector has yellow pin");
                db.Data.Dark=true;main.Draw(false);Pump(250);
                var darkDial=Find<Dial>(main).First();
                var darkPin=Find<System.Windows.Shapes.Rectangle>(darkDial).Single(x=>x.Width==8&&x.Height==8);
                Assert(darkPin.Fill==Palette.Black&&!darkPin.IsHitTestVisible,"white sector has black pin");
                Snapshot(darkDial,"pin",440,440);
                var panel=Find<Surface>(main).First(c=>c.Width==342&&c.Height==202);
                panel.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice,0){RoutedEvent=Mouse.MouseEnterEvent});Pump(460);
                Shot(main,"cut");
                Click(main,"限制清单");Shot(main,"list");
                Click(main,"专注记录");Shot(main,"log");
                Click(main,"专注台");
                Click(main,"自定义时长");
                Find<TextBox>(main).First().Text="39";
                Click(main,"确定");
                Assert(db.Data.Plans[0].Minutes==39,"custom minutes");
                Click(main,"限制 QQ");
                Assert(!db.Data.Plans[0].Files.Contains("QQ.exe"),"toggle off");
                Click(main,"限制 QQ");
                Assert(db.Data.Plans[0].Files.Contains("QQ.exe"),"toggle on");
                Click(main,"预览锁定动画");
                Click(main,"QQ");
                Assert(main.shield.Example&&main.shield.IsVisible,"QQ preview");
                Pump(690);
                Assert(Find<FoldMark>(main.shield).Count()==1,"fold animation loaded");
                Snapshot((FrameworkElement)main.shield.Content,"fold-preview",(int)main.shield.ActualWidth,(int)main.shield.ActualHeight);
                Click(main.shield,"关闭锁定页");
                Assert(!main.shield.IsVisible,"dismiss preview");
                var exampleBounds=new Win.Rect{L=-12000,T=-12000,R=-10634,B=-11232};
                var plan=db.Data.Plans[0];
                main.shield.Cover(new Target("QQ","QQ.exe"),exampleBounds,plan,null,true);
                Pump(1100);
                main.shield.UpdateTime(new Round{Start=Round.Now,End=Round.Now+2343000});
                main.shield.UpdateLayout();
                Snapshot((FrameworkElement)main.shield.Content,"fold-qq",(int)main.shield.ActualWidth,(int)main.shield.ActualHeight);
                Assert(!Find<Button>(main.shield).Any(x=>x.IsVisible&&AutomationProperties.GetName(x)=="放行一次"),"no permit in standard mode");
                Click(main.shield,"返回专注");
                Assert(!main.shield.IsVisible&&main.IsVisible,"return from lock");
                main.Start(true);Pump(400);
                Assert(!main.watch.Active,"trial never touches live processes");
                db.Data.Running.End=Round.Now-1;main.Tick();Pump(320);
                Assert(db.Data.Running==null&&db.History.Count==1,"timer finished");
                main.Draw(false);
                var samplePath=Path.Combine(folder,"WindowSample.exe");
                var target=new Target("窗口测试",samplePath);
                Assert(!target.Matches(@"C:\elsewhere\WindowSample.exe"),"path match");
                Assert(!Win.AllowedTarget(Path.Combine(Environment.SystemDirectory,"taskmgr.exe")),"exclude Windows");
                db.Data.Apps=new List<Target>{target};
                db.Data.Plans[0].Files=new List<string>{samplePath};
                db.Data.Plans[0].Mode=0;
                main.Draw(false);main.Start(false);
                sample=Process.Start(new ProcessStartInfo(samplePath){UseShellExecute=false});
                IntPtr h=IntPtr.Zero;
                for(int n=0;n<45&&db.Data.Running.Hits==0;n++){
                    sample.Refresh();h=sample.MainWindowHandle;
                    if(h!=IntPtr.Zero)Win.SetForegroundWindow(h);
                    Pump(90);
                }
                sample.Refresh();if(h==IntPtr.Zero)h=sample.MainWindowHandle;
                Info("hwnd "+h+" foreground "+Win.GetForegroundWindow()+" shield "+main.shield.Handle+" hits "+db.Data.Running.Hits+" active "+main.watch.Active+" file "+Win.Image(Win.Pid(h)));
                Assert(db.Data.Running.Hits==1,"one foreground hit");
                Pump(1100);Assert(Win.IsIconic(h),"target minimized");
                Assert(main.shield.IsVisible,"shield visible");
                Assert(!Find<Button>(main.shield).First(x=>AutomationProperties.GetName(x)=="放行一次").IsEnabled,"soft permit waits");
                Win.Rect b;Win.GetWindowRect(main.shield.Handle,out b);
                Info("geometry "+b.L+","+b.T+" to "+b.R+","+b.B);
                Assert(b.L==140&&b.T==120&&b.R-b.L==740&&b.B-b.T==490,"cover matches window");
                Snapshot((FrameworkElement)main.shield.Content,"shield",(int)main.shield.ActualWidth,(int)main.shield.ActualHeight);
                var session=db.Data.Running;
                main.Hide();
                Click(main.shield,"关闭锁定页");
                Assert(!main.shield.IsVisible&&!main.IsVisible,"dismiss without restoring dashboard");
                Assert(main.watch.Active&&db.Data.Running==session&&Win.IsIconic(h),"session and block persist after close");
                Assert(main.watch.Permit(),"grant for original sample window");
                // ShowWindowAsync posts to the sample process. Wait for its restore,
                // then give the foreground hook time to catch an accidental re-block.
                for(int n=0;n<40&&Win.IsIconic(h);n++)Pump(50);
                Pump(700);
                Info("restored "+!Win.IsIconic(h)+" foreground "+Win.GetForegroundWindow()+" hits "+db.Data.Running.Hits);
                Assert(!sample.HasExited&&Win.IsWindowVisible(h)&&!Win.IsIconic(h)&&db.Data.Running.Hits==1,"allowed once");
                main.Show();
                main.End("测试 ' / 中文");Pump(300);
                Assert(!main.watch.Active&&!main.shield.IsVisible,"stopped");
                if(sample!=null&&!sample.HasExited)sample.CloseMainWindow();
                db.Data.Plans[0].Mode=1;
                main.Start(false);Pump(250);
                Click(main,"■    提前结束");
                var confirm=Find<Button>(main).First(x=>AutomationProperties.GetName(x)=="确认结束");
                Find<TextBox>(main).First().Text="提前结束测试";Pump(300);
                Assert(!confirm.IsEnabled,"standard exit waits 60 seconds");
                db.Data.Running.End=Round.Now-1;main.Tick();Pump(300);
                Assert(!main.watch.Active&&!main.shield.IsVisible,"natural expiry releases guard");
                main.Draw(false);
                db.Data.Plans[0].Mode=2;
                main.Start(false);Pump(240);
                Click(main,"■    紧急解锁");
                var unlock=Find<Button>(main).First(x=>AutomationProperties.GetName(x)=="确认解锁");
                Assert(!unlock.IsEnabled,"strict confirmation required");
                Find<TextBox>(main).First().Text="解锁";Pump(300);
                Assert(unlock.IsEnabled,"strict emergency exit available");
                Click(main,"确认解锁");
                Assert(db.Data.Running==null,"emergency exit");
                main.Cleanup();main.Close();
            }
            using(var again=new Store(dbFolder)){
                Assert(again.History.Count==4&&again.History[2].Reason=="测试 ' / 中文"&&again.Data.Running==null,"sqlite round trip");
            }
            Info("ALL PASS");return 0;
        }catch(Exception ex){Info("ERROR "+ex);return 1;}
        finally{if(sample!=null&&!sample.HasExited)sample.CloseMainWindow();app.Shutdown();}
    }
 }
}
