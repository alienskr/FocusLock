using System;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Linq;
using Forms=System.Windows.Forms;
using System.Reflection;

[assembly: AssemblyTitle("FocusLock")]
[assembly: AssemblyVersion("0.1.11.0")]
namespace FocusLock {
 static class Program {
    [STAThread]
    static int Main(string[] args){
#if TEST
        return Checks.Run();
#elif FLOAT_PREVIEW
        return FloatPreview.Run();
#else
        bool loginStart=args.Length==1&&args[0]==LoginShortcut.Argument;
        bool first;
        using(var mutex=new Mutex(true,@"Local\FocusLock_desktop_v01",out first)){
            if(!first){
                if(loginStart)return 0;
                EventWaitHandle existing;
                if(EventWaitHandle.TryOpenExisting(@"Local\FocusLock_open_v01",out existing))
                    using(existing)existing.Set();
                return 0;
            }
            try{
                using(var signal=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\FocusLock_open_v01"))
                using(var db=new Store(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"FocusLock"))){
                    var app=new Application{ShutdownMode=ShutdownMode.OnMainWindowClose};
                    var main=new Dashboard(db,false,loginStart);
                    app.MainWindow=main;
                    var listener=ThreadPool.RegisterWaitForSingleObject(signal,delegate(object o,bool timeout){
                        main.Dispatcher.BeginInvoke(new Action(main.Restore));
                    },null,-1,false);
                    app.DispatcherUnhandledException+=delegate(object o,DispatcherUnhandledExceptionEventArgs e){
                        main.Cleanup();e.Handled=true;MessageBox.Show("已停止窗口拦截。\n"+e.Exception.Message,"FocusLock");
                        app.Shutdown(1);
                    };
                    int code=loginStart?app.Run():app.Run(main);
                    listener.Unregister(null);
                    return code;
                }
            }catch(Exception ex){MessageBox.Show(ex.Message,"FocusLock");return 1;}
        }
#endif
    }
 }
 partial class Dashboard : Window {
    internal static readonly string[] Modes={"温和","标准","严格"};
    readonly Store db;
    readonly State state;
    Plan Current {get{return state.Plans[state.Selected];}}
    Round Active {get{return state.Running;}}
    internal readonly Shield shield;
    internal readonly Watch watch;
    Forms.NotifyIcon tray;
    readonly DispatcherTimer timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(220)};
    bool closed,exit;
    long lastSecond;
    internal Dashboard(Store storage,bool testing,bool loginStart=false){
        db=storage;state=db.Data;
        login=new LoginShortcut(testing?null:Environment.GetFolderPath(Environment.SpecialFolder.Startup,Environment.SpecialFolderOption.DoNotVerify),
            Assembly.GetExecutingAssembly().Location);
        Title="FocusLock  /  专注控制台";
        Width=Math.Min(1296,SystemParameters.WorkArea.Width*.94);
        Height=Math.Min(840,SystemParameters.WorkArea.Height*.94);
        MinWidth=790;MinHeight=550;
        WindowStartupLocation=WindowStartupLocation.CenterScreen;
        shield=new Shield(ReturnFromLock,Permit);
        shield.IsVisibleChanged+=delegate{SyncQuick();};
        watch=new Watch(Cover,Hit);
        if(Active!=null&&Active.Left==0)db.Finish("");
        if(!testing)InitTray();
        Content=root;
        KeyDown+=delegate(object sender,System.Windows.Input.KeyEventArgs e){
            if(e.Key==System.Windows.Input.Key.Escape&&overlay!=null)Dismiss();
        };
        if(Active!=null&&!Active.Trial)StartWatching();
        timer.Tick+=delegate{Tick();};timer.Start();
        Closing+=delegate(object sender,System.ComponentModel.CancelEventArgs e){
            if((Active!=null||QuickEnabled)&&!exit&&!closed&&!testing){
                e.Cancel=true;Hide();Balloon(Active==null?"悬浮窗仍在运行，可从托盘退出。":"专注仍在进行，双击托盘图标可返回。");
            }
        };
        Closed+=delegate{Cleanup();};
        StateChanged+=delegate{if(WindowState==WindowState.Minimized&&tray!=null)Hide();};
        Draw(!loginStart);
    }
    public void Restore(){
        if(closed)return;
        FinishStartup();
        if(!IsVisible)Show();
        if(WindowState==WindowState.Minimized)WindowState=WindowState.Normal;
        Activate();
    }
    void InitTray(){
        var menu=new Forms.ContextMenuStrip();
        menu.Items.Add("打开专注台",null,delegate{Restore();});
        var floating=new Forms.ToolStripMenuItem("悬浮窗");
        for(int i=0;i<QuickFace.Names.Length;i++){
            int choice=i;
            floating.DropDownItems.Add(QuickFace.Names[i],null,delegate{ChooseQuick(choice);});
        }
        floating.DropDownOpening+=delegate{
            for(int i=0;i<QuickFace.Names.Length;i++)
                ((Forms.ToolStripMenuItem)floating.DropDownItems[i]).Checked=i==(QuickEnabled?PreferredStyle:0);
        };
        floating.DropDownItems.Add(new Forms.ToolStripSeparator());
        floating.DropDownItems.Add("样式自定义…",null,delegate{
            Restore();
            if(overlay==null||settingsOpen)QuickStyles();
        });
        menu.Items.Add(floating);
        updateMenu=menu.Items.Add("检查更新",null,delegate{CheckUpdates();});
        menu.Items.Add("提前结束",null,delegate{Restore();if(Active!=null)StopDialog();});
        menu.Items.Add("退出 FocusLock",null,delegate{
            Restore();
            if(Active!=null){
                Confirm("退出并解除限制？","专注将提前结束，所有窗口限制都会解除。","结束并退出",delegate{
                    End("从托盘退出");exit=true;Close();
                });
            }else{exit=true;Close();}
        });
        tray=new Forms.NotifyIcon{Icon=System.Drawing.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location),
            ContextMenuStrip=menu,Text="FocusLock",Visible=true};
        tray.MouseDoubleClick+=delegate{Restore();};
    }
    void Balloon(string text){if(tray!=null)tray.ShowBalloonTip(3000,"FocusLock",text,Forms.ToolTipIcon.Info);}
    public void Cleanup(){
        if(closed)return;closed=true;timer.Stop();watch.Dispose();
        CancelUpdateCheck();
        FinishStartup();
        if(quick!=null)quick.Destroy();
        if(tray!=null){tray.Visible=false;tray.Dispose();tray=null;}
        shield.Destroy();
    }
    void StartWatching(){watch.Start(state.Apps.Where(a=>Current.Files.Contains(a.File)).ToList());}
    internal void Start(bool trial){
        if(Active!=null)return;
        var now=Round.Now;
        state.Running=new Round{Name=Current.Name,Start=now,End=now+(trial?15000:Current.Minutes*60000),Trial=trial};
        db.Save();
        if(!trial)StartWatching();
        Draw(false);
    }
    bool Cover(Target target,Win.Rect rect){
        if(Active==null||Active.Left==0||Active.Trial)return false;
        shield.Cover(target,rect,Current,Active,false);
        return true;
    }
    void Hit(){if(Active==null)return;Active.Hits++;db.Save();RefreshStats();}
    internal void Example(Target a){
        if(!Current.Files.Contains(a.File)){Notice("允许打开","当前方案没有限制 "+a.Name+"。");return;}
        Win.Rect r;
        Win.GetWindowRect(new WindowInteropHelper(this).Handle,out r);
        int mx=(r.R-r.L)/9,my=(r.B-r.T)/9;
        r.L+=mx;r.R-=mx;r.T+=my;r.B-=my;
        shield.Cover(a,r,Current,Active,true);
        if(Active!=null&&Active.Trial)Hit();
    }
    void ReturnFromLock(){shield.Hide();Restore();}
    void Permit(){
        bool example=shield.Example;
        shield.Hide();
        if(example){Restore();return;}
        if(!watch.Permit())Restore();
    }
    internal void End(string why){
        watch.Stop();shield.Hide();
        db.Finish(why);Dismiss();Draw(false);
    }
    internal static string Format(int seconds){return (seconds/60).ToString("00")+":"+(seconds%60).ToString("00");}
    internal void Tick(){
        if(Active!=null&&Active.Left==0){
            End("");Balloon("专注完成，应用限制已解除。");
            if(IsVisible)Notice("专注完成","本轮已结束，所有限制均已解除。");
            return;
        }
        if(waitTick!=null)waitTick();
        long sec=Round.Now/1000;
        if(sec==lastSecond)return;
        lastSecond=sec;
        SetRunningLabel();
        if(clock!=null)clock.Text=DateTime.Now.ToString("yyyy.MM.dd    HH:mm:ss");
        if(dial!=null)dial.Update(Current,Active);
        if(shield.IsVisible)shield.UpdateTime(Active);
        if(Active!=null)SyncQuick();
        if(tray!=null)tray.Text=Active==null?"FocusLock":"FocusLock   "+Format(Active.Left);
        if(Active!=null||sec%60==0)RefreshStats();
    }
 }
}
