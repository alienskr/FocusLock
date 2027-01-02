using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Automation;
using System.Windows.Media;

namespace FocusLock {
 // The per-user shortcut itself is the setting. No second flag in the database.
 sealed class LoginShortcut {
    internal const string Argument="--startup";
    const string Description="FocusLock / 登录时启动到系统托盘";
    internal enum Status {Off,On,Moved,Conflict,Unavailable}
    readonly string folder,exe;
    internal LoginShortcut(string directory,string executable){
        folder=directory;exe=executable;
    }
    internal string LinkPath {get{return Path.Combine(folder,"FocusLock.lnk");}}
    Status Inspect(bool save){
        if(String.IsNullOrWhiteSpace(folder))return Status.Unavailable;
        if(!save&&!File.Exists(LinkPath))return Status.Off;
        dynamic shell=null,link=null;
        try{
            shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell",true));
            link=shell.CreateShortcut(LinkPath);
            if(File.Exists(LinkPath)){
                if((File.GetAttributes(LinkPath)&FileAttributes.ReparsePoint)!=0||
                    (string)link.Description!=Description||(string)link.Arguments!=Argument)
                    return Status.Conflict;
                if(!save)return String.Equals((string)link.TargetPath,exe,StringComparison.OrdinalIgnoreCase)?Status.On:Status.Moved;
            }
            if(!save)return Status.Off;
            link.TargetPath=exe;
            link.Arguments=Argument;
            link.Description=Description;
            link.WorkingDirectory=Path.GetDirectoryName(exe);
            link.Save();
            return Status.On;
        }finally{
            if(link!=null)Marshal.ReleaseComObject((object)link);
            if(shell!=null)Marshal.ReleaseComObject((object)shell);
        }
    }
    internal Status Read(){
        try{return Inspect(false);}
        catch(Exception){return Status.Unavailable;}
    }
    internal bool Set(bool enable){
        try{
            Status old=Inspect(false);
            if(old==Status.Conflict||old==Status.Unavailable)return false;
            if(enable){
                Directory.CreateDirectory(folder);
                if(Inspect(true)!=Status.On)return false;
            }else if(old!=Status.Off)File.Delete(LinkPath);
            return Inspect(false)==(enable?Status.On:Status.Off);
        }catch(Exception){return false;}
    }
 }

 partial class Dashboard {
    internal LoginShortcut login;
    void LoginRow(Surface panel){
        var row=new Surface(p,464,68,Brushes.Transparent);
        row.T("开机自启",0,9,190,16,p.Ink,true);
        var hint=row.T("",0,36,346,13,p.Muted);
        var label=row.T("",345,23,60,13,p.Muted,true,true);
        var track=row.Sub(416,20,48,26);
        var thumb=track.Box(3,3,20,20,p.Panel);
        var shift=new TranslateTransform();thumb.RenderTransform=shift;
        var current=login.Read();
        Action<bool> paint=null;
        var toggle=panel.Hot(row,26,76,"开机自启",delegate{
            var before=login.Read();
            bool stale=before!=current;
            bool ok=stale||login.Set(current!=LoginShortcut.Status.On);
            current=login.Read();
            paint(true);
            if(stale)hint.Text="启动项已在外部更改，状态已刷新。";
            else if(!ok)hint.Text="无法更改启动项，请检查启动文件夹的权限。";
        });
        paint=animate=>{
            bool on=current==LoginShortcut.Status.On;
            bool blocked=current==LoginShortcut.Status.Conflict||current==LoginShortcut.Status.Unavailable;
            toggle.IsEnabled=!blocked;
            track.Background=on?Palette.Signal:p.Chip;
            thumb.Fill=on?Palette.Black:p.Panel;
            if(animate)Surface.Animate(shift,TranslateTransform.XProperty,shift.X,on?22:0,160);
            else shift.X=on?22:0;
            label.Text=blocked?"不可用":on?"已开启":current==LoginShortcut.Status.Moved?"旧路径":"已关闭";
            hint.Text=current==LoginShortcut.Status.Moved?"启动项指向旧位置，点击切换到当前程序。":
                current==LoginShortcut.Status.Conflict?"启动文件夹已有同名快捷方式，请先检查。":
                blocked?"无法读取 Windows 启动项。":"登录 Windows 后自动运行，主窗口收至托盘。";
            AutomationProperties.SetItemStatus(toggle,label.Text);
            toggle.ToolTip=hint.Text;
        };
        paint(false);
    }
 }
}
