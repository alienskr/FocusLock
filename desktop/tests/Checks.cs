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
using System.Threading.Tasks;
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
    static void UpdateChecks(Dashboard main){
        const string next="{\"tag_name\":\"v0.1.10\",\"assets\":[{\"name\":\"FocusLock-0.1.10-win-x64.zip\",\"state\":\"uploaded\",\"browser_download_url\":\"https://example.invalid/file\"}]}";
        var newer=Updates.Parse(next);
        Assert(newer.Version>new Version(0,1,9)&&newer.Download=="https://github.com/alienskr/FocusLock/releases/download/v0.1.10/FocusLock-0.1.10-win-x64.zip","numeric release ordering and fixed repository link");
        Assert(Updates.Parse("{\"tag_name\":\"v0.2.0\"}").Download==null,"missing archive falls back to release page");
        foreach(var bad in new[]{"{\"tag_name\":\"v1.0.0\",\"draft\":true}","{\"tag_name\":\"v1.0.0\",\"prerelease\":true}","{\"tag_name\":\"v1.0.0/invalid\"}"}){
            try{Updates.Parse(bad);throw new Exception("invalid release accepted");}catch(InvalidDataException){}
        }
        Assert(true,"drafts, pre-releases and invalid tags ignored");
        var delayed=new TaskCompletionSource<Updates>();
        CancellationToken token=CancellationToken.None;
        main.fetchUpdate=t=>{token=t;return delayed.Task;};
        Click(main,"设置");Click(main,"检查更新");Click(main,"取消");
        delayed.SetResult(newer);Pump(100);
        Assert(token.IsCancellationRequested&&!Find<Button>(main).Any(b=>AutomationProperties.GetName(b)=="下载新版 ZIP"),"cancelled check does not reopen a dialog");
        main.fetchUpdate=t=>Task.FromResult(newer);
        Click(main,"设置");Click(main,"检查更新");
        Assert(Find<Button>(main).Any(b=>AutomationProperties.GetName(b)=="下载新版 ZIP"),"new releases offer download");
        Snapshot(Find<Surface>(main).First(s=>s.Width==508&&s.Height==278),"update-found",508,278);
        Click(main,"关闭");
        main.fetchUpdate=t=>{throw new System.Net.Http.HttpRequestException("offline");};
        Click(main,"设置");Click(main,"检查更新");
        main.fetchUpdate=t=>Task.FromResult(Updates.Parse("{\"tag_name\":\"v0.1.6\"}"));
        Click(main,"重试");
        Assert(Find<TextBlock>(main).Any(t=>t.Text=="暂无可用更新"),"offline retry offers no downgrade");
        Click(main,"关闭");
        main.fetchUpdate=Updates.Fetch;
    }
    static Process sample;
    public static int Run(){
        File.WriteAllText(log,"");
        var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        app.DispatcherUnhandledException+=delegate(object o,DispatcherUnhandledExceptionEventArgs e){Info("ERROR "+e.Exception);e.Handled=true;Environment.Exit(3);};
        string dbFolder=Path.Combine(folder,"db-"+Guid.NewGuid().ToString("N"));
        try{
            if(Environment.GetCommandLineArgs().Contains("--check-release")){
                var online=Updates.Fetch(CancellationToken.None).GetAwaiter().GetResult();
                Info("Latest v"+online.Version+" / "+online.Download);
                return 0;
            }
            CompareTitles();
            if(Environment.GetCommandLineArgs().Contains("--titles"))return 0;
            using(var db=new Store(dbFolder)){
                var main=new Dashboard(db,true);
                app.MainWindow=main;main.ShowActivated=false;
                main.Left=-12000;main.Top=-12000;main.WindowStartupLocation=WindowStartupLocation.Manual;
                main.ShowInTaskbar=false;main.Show();
                Assert(Find<StartupUnlock>(main).Any()==SystemParameters.ClientAreaAnimation,"startup follows Windows animation setting");
                if(SystemParameters.ClientAreaAnimation){
                    Pump(310);
                    var opening=Find<StartupUnlock>(main).Single();
                    Assert(opening.Time>0&&opening.Time<1000,"startup plays over dashboard");
                    Pump(900);
                }else Pump(300);
                Assert(!Find<StartupUnlock>(main).Any()&&db.Data.Running==null,"startup leaves dashboard ready");
                main.Hide();main.Show();Pump(120);
                Assert(!Find<StartupUnlock>(main).Any(),"showing dashboard again skips startup");
                var pose=new StartupUnlock{Width=1280,Height=800,Time=56*1000.0/120};
                Snapshot(pose,"startup-hex",1280,800);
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
                main.Draw(false);
                Assert(main.quick==null,"float is opt-in");
                Click(main,"设置");
                Snapshot(Find<Surface>(main).First(s=>s.Width==516&&s.Height==486),"float-settings",516,486);
                Click(main,"样式自定义");
                Assert(Find<QuickFace>(main).Count()==3,"all three floating styles previewed");
                Click(main,"计时中");
                Click(main,QuickFace.Names[2]);
                Snapshot(Find<Surface>(main).First(s=>s.Width==742&&s.Height==414),"styles-dark",742,414);
                Click(main,"取消");
                Assert(main.quick==null&&db.Data.FloatStyle==0&&db.Data.Running==null,"preview and cancel leave settings and timer alone");
                db.Data.Dark=false;main.Draw(false);
                Click(main,"设置");
                Click(main,"样式自定义");
                Snapshot(Find<Surface>(main).First(s=>s.Width==742&&s.Height==414),"styles-light",742,414);
                Click(main,QuickFace.Names[1]);
                Click(main,"应用并显示");
                Assert(main.quick.IsVisible&&main.quick.Topmost&&!main.quick.ShowInTaskbar,"topmost strip from settings");
                main.Hide();
                main.QuickClick();Pump(220);
                var started=db.Data.Running;
                Assert(started!=null&&!started.Trial&&main.watch.Active&&!main.IsVisible,"quick start while dashboard hidden");
                main.ChooseQuick(2);Pump(200);
                Assert(main.quick.Width==88&&db.Data.Running==started,"dial switch preserves session");
                main.QuickClick();Pump(220);
                Assert(main.IsVisible&&db.Data.Running==started,"running float opens dashboard without restarting");
                UpdateChecks(main);
                Assert(main.watch.Active&&db.Data.Running==started,"checking updates keeps focus active");
                Click(main,"设置");
                Click(main,"样式自定义");
                Click(main,QuickFace.Names[3]);
                Assert(main.quick.Width==88&&db.Data.FloatStyle==2,"preview leaves live dial unchanged");
                Click(main,"应用样式");
                Assert(db.Data.FloatStyle==3&&db.Data.Running==started&&main.watch.Active,"style applied without restarting timer");
                Win.Rect edge;Win.GetWindowRect(new WindowInteropHelper(main.quick).Handle,out edge);
                Assert(edge.R==System.Windows.Forms.Screen.PrimaryScreen.WorkingArea.Right,"edge tag docks on the right");
                ((QuickFace)main.quick.Content).Hover(true);Pump(300);
                Assert(Find<TextBlock>(main.quick).Any(t=>t.Text==plan.Name),"expanded tag shows current plan");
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
                Assert(!main.quick.IsVisible,"shield hides floating window");
                Assert(!Find<Button>(main.shield).First(x=>AutomationProperties.GetName(x)=="放行一次").IsEnabled,"soft permit waits");
                Win.Rect b;Win.GetWindowRect(main.shield.Handle,out b);
                Info("geometry "+b.L+","+b.T+" to "+b.R+","+b.B);
                Assert(b.L==140&&b.T==120&&b.R-b.L==740&&b.B-b.T==490,"cover matches window");
                Snapshot((FrameworkElement)main.shield.Content,"shield",(int)main.shield.ActualWidth,(int)main.shield.ActualHeight);
                var session=db.Data.Running;
                main.Hide();
                Click(main.shield,"关闭锁定页");
                Assert(!main.shield.IsVisible&&!main.IsVisible,"dismiss without restoring dashboard");
                Assert(main.quick.IsVisible,"float returns after shield closes");
                main.quick.Close();Pump(120);
                Assert(main.quick==null&&db.Data.Running==session,"hiding float leaves timer running");
                Assert(db.Data.FloatHidden&&db.Data.FloatStyle==3,"hiding keeps the preferred style");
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
                Assert(again.Data.FloatHidden&&again.Data.FloatStyle==3,"style and visibility survive relaunch");
                var reopened=new Dashboard(again,true);
                app.MainWindow=reopened;reopened.Left=-12000;reopened.Top=-12000;
                reopened.WindowStartupLocation=WindowStartupLocation.Manual;
                reopened.ShowInTaskbar=false;reopened.ShowActivated=false;reopened.Show();
                if(SystemParameters.ClientAreaAnimation){
                    var key=new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(reopened),0,Key.Escape){
                        RoutedEvent=Keyboard.PreviewKeyDownEvent};
                    reopened.RaiseEvent(key);
                    Assert(key.Handled&&!Find<StartupUnlock>(reopened).Any(),"Escape skips startup");
                }
                Click(reopened,"设置");Click(reopened,"显示");
                Assert(reopened.quick.IsVisible&&reopened.quick.Width==174,"show restores the saved edge tag");
                reopened.Cleanup();reopened.Close();
                Assert(again.History.Count==4&&again.History[2].Reason=="测试 ' / 中文"&&again.Data.Running==null,"sqlite round trip");
            }
            using(var saved=new Store(dbFolder)){
                var restored=new Dashboard(saved,true);
                restored.ShowActivated=false;restored.Left=-12000;restored.Top=-12000;
                restored.WindowStartupLocation=WindowStartupLocation.Manual;
                restored.ShowInTaskbar=false;restored.Show();
                if(SystemParameters.ClientAreaAnimation){
                    Assert(restored.quick==null,"quick window waits for startup");
                    var opening=Find<StartupUnlock>(restored).Single();
                    var click=new MouseButtonEventArgs(Mouse.PrimaryDevice,0,MouseButton.Left){RoutedEvent=UIElement.MouseLeftButtonUpEvent};
                    opening.RaiseEvent(click);
                    Assert(click.Handled&&!Find<StartupUnlock>(restored).Any()&&saved.Data.Running==null,"skip click consumed");
                }
                Assert(restored.quick!=null&&restored.quick.IsVisible&&restored.quick.Width==174,"enabled style returns on startup");
                restored.Cleanup();restored.Close();
            }
            Info("ALL PASS");return 0;
        }catch(Exception ex){Info("ERROR "+ex);return 1;}
        finally{if(sample!=null&&!sample.HasExited)sample.CloseMainWindow();app.Shutdown();}
    }
 }
}
