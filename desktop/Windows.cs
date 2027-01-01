using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;

namespace FocusLock {
 static class Win {
    [StructLayout(LayoutKind.Sequential)]
    public struct Rect {public int L,T,R,B;}
    public delegate void EventProc(IntPtr hook,uint ev,IntPtr window,int obj,int child,uint thread,uint at);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h,out Rect r);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
    [DllImport("user32.dll")] public static extern bool ShowWindowAsync(IntPtr h,int cmd);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr SetWinEventHook(uint min,uint max,IntPtr module,EventProc proc,uint pid,uint tid,uint flags);
    [DllImport("user32.dll")] public static extern bool UnhookWinEvent(IntPtr h);
    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint rights,bool inherit,uint id);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr h,uint flags,StringBuilder path,ref int size);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    public static readonly uint Self=(uint)Process.GetCurrentProcess().Id;
    public static uint Pid(IntPtr h){uint p;GetWindowThreadProcessId(h,out p);return p;}
    public static string Image(uint pid){
        if(pid==0||pid==Self)return null;
        var h=OpenProcess(0x1000,false,pid);if(h==IntPtr.Zero)return null;
        try{int size=32768;var path=new StringBuilder(size);return QueryFullProcessImageName(h,0,path,ref size)?path.ToString():null;}
        finally{CloseHandle(h);}
    }
    public static bool AllowedTarget(string file){
        if(String.IsNullOrEmpty(file)||!file.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))return false;
        if(file.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.Windows)+@"\",StringComparison.OrdinalIgnoreCase))return false;
        return !new[]{"explorer.exe","dwm.exe","winlogon.exe","taskmgr.exe","sihost.exe","focuslock.exe","shellexperiencehost.exe",
            "startmenuexperiencehost.exe","searchhost.exe","logonui.exe","csrss.exe","lsass.exe","services.exe","svchost.exe","runtimebroker.exe"}
            .Contains(Path.GetFileName(file),StringComparer.OrdinalIgnoreCase);
    }
 }
 // A foreground hook is local to this desktop. No code is loaded into other processes.
 sealed class Watch : IDisposable {
    readonly Win.EventProc eventProc;
    readonly DispatcherTimer fallback;
    readonly Dispatcher dispatcher;
    readonly Func<Target,Win.Rect,bool> cover;
    readonly Action afterHit;
    List<Target> targets;
    IntPtr hook,exempt,last,blocked;
    uint blockedPid,lastPid;
    bool queued,handling;
    long grantAt,checkedAt,blockedAt;
    public bool Active {get{return targets!=null;}}
    public Watch(Func<Target,Win.Rect,bool> show,Action hit){
        cover=show;afterHit=hit;dispatcher=Dispatcher.CurrentDispatcher;
        eventProc=OnForeground;
        fallback=new DispatcherTimer(DispatcherPriority.Normal){Interval=TimeSpan.FromMilliseconds(140)};
        fallback.Tick+=delegate{Check();};
    }
    public void Start(List<Target> list){
        Stop();targets=list;
        hook=Win.SetWinEventHook(3,3,IntPtr.Zero,eventProc,0,0,2);
        fallback.Start();
        QueueCheck();
    }
    void OnForeground(IntPtr id,uint kind,IntPtr hwnd,int obj,int child,uint thread,uint at){
        if(Active && hwnd!=IntPtr.Zero){last=IntPtr.Zero;QueueCheck();}
    }
    void QueueCheck(){
        if(queued)return;queued=true;
        dispatcher.BeginInvoke(DispatcherPriority.Send,new Action(delegate{queued=false;Check();}));
    }
    public void Check(){
        if(!Active||handling)return;
        var h=Win.GetForegroundWindow();
        if(h==IntPtr.Zero||Win.IsIconic(h)||!Win.IsWindowVisible(h))return;
        var pid=Win.Pid(h);
        if(exempt!=IntPtr.Zero){
            if(h==exempt&&pid==blockedPid){grantAt=0;return;}
            if(grantAt==0||Round.Now-grantAt>1500)exempt=IntPtr.Zero;
        }
        if(pid==Win.Self)return;
        // Foreground notifications can repeat before an asynchronous minimize
        // completes. Keep the existing cover and count the attempt only once.
        if(h==blocked&&pid==blockedPid&&Round.Now-blockedAt<450){
            if(Round.Now-blockedAt>=140)Win.ShowWindowAsync(h,7);
            return;
        }
        if(h==last&&pid==lastPid&&Round.Now-checkedAt<1600)return;
        var image=Win.Image(pid);
        if(image==null)return;
        Target item=targets.FirstOrDefault(t=>t.Matches(image));
        if(item==null||!Win.AllowedTarget(image)){last=h;lastPid=pid;checkedAt=Round.Now;return;}
        Win.Rect rect;
        if(!Win.GetWindowRect(h,out rect)||rect.R<=rect.L||rect.B<=rect.T||Win.GetForegroundWindow()!=h)return;
        handling=true;
        try {
            blocked=h;blockedPid=pid;blockedAt=Round.Now;
            if(!cover(item,rect))return;
            // Minimize only the foreground window we verified. Never terminate a process.
            if(Win.Pid(h)==pid)Win.ShowWindowAsync(h,7); // SW_SHOWMINNOACTIVE
            afterHit();
        } finally {handling=false;}
    }
    public bool Permit(){
        if(!Active||blocked==IntPtr.Zero||Win.Pid(blocked)!=blockedPid)return false;
        exempt=blocked;grantAt=Round.Now;blockedAt=0;
        Win.ShowWindowAsync(blocked,9);Win.SetForegroundWindow(blocked);
        return true;
    }
    public void Stop(){
        targets=null;fallback.Stop();
        if(hook!=IntPtr.Zero){Win.UnhookWinEvent(hook);hook=IntPtr.Zero;}
        blocked=exempt=last=IntPtr.Zero;
    }
    public void Dispose(){Stop();}
 }
}
