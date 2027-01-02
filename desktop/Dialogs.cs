using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.IO;
using Microsoft.Win32;

namespace FocusLock {
 partial class Dashboard {
    Grid overlay;
    bool settingsOpen;
    Action waitTick;
    void Dismiss(){
        CancelUpdateCheck();
        settingsOpen=false;
        waitTick=null;
        if(overlay==null)return;
        root.Children.Remove(overlay);
        overlay=null;screen.IsEnabled=true;
    }
    Surface Popup(string en,string title,double height,double width=462){
        FinishStartup();
        Dismiss();
        screen.IsEnabled=false;
        overlay=new Grid{Background=Palette.ColorOf("99161616"),Focusable=true};
        root.Children.Add(overlay);
        var s=new Surface(p,width,height,p.Panel){Clip=Surface.Cut(width,height,0,27)};
        s.Box(0,0,width,5,p.Ink);
        s.Title(en,title,26,22);
        overlay.Children.Add(s);
        overlay.MouseLeftButtonDown+=delegate(object source,MouseButtonEventArgs e){if(e.OriginalSource==overlay)Dismiss();};
        overlay.Focus();
        if(SystemParameters.ClientAreaAnimation){
            var clip=new RectangleGeometry(new Rect(0,0,width,height));var t=new ScaleTransform(1,0);clip.Transform=t;
            var shape=new CombinedGeometry(GeometryCombineMode.Intersect,s.Clip,clip);s.Clip=shape;
            Surface.Animate(t,ScaleTransform.ScaleYProperty,0,1,270);
        }
        return s;
    }
    static TextBlock Info(Surface s,string label,double y,double size=14){
        var t=s.T(label,26,y,s.Width-52,size,s.P.Muted);
        t.TextWrapping=TextWrapping.Wrap;t.LineHeight=size*1.66;return t;
    }
    TextBox Field(Surface s,string label,string value,double y,int limit){
        s.T(label,26,y,s.Width-52,14,p.Ink,true);
        var box=new TextBox{FontSize=16,Text=value,MaxLength=limit,Height=42,Width=s.Width-52,Background=p.Paper,
            Foreground=p.Ink,BorderBrush=p.Line,SelectionBrush=Palette.ColorOf("777777"),CaretBrush=p.Ink,
            Padding=new Thickness(10,0,10,0),VerticalContentAlignment=VerticalAlignment.Center};
        s.Put(box,26,y+26);
        box.GotFocus+=delegate{box.BorderBrush=p.Ink;};box.LostFocus+=delegate{box.BorderBrush=p.Line;};
        return box;
    }
    Button Footer(Surface s,string yes,Action confirm,bool cancel=true){
        double y=s.Height-72;
        if(cancel)s.Btn("取消",s.Width-280,y,95,43,Dismiss);
        return s.Btn(yes,s.Width-173,y,147,43,confirm,p.Ink,p.Panel);
    }
    void Notice(string title,string message){
        var m=Popup("FOCUSLOCK",title,260);
        Info(m,message,83);
        Footer(m,"知道了",Dismiss,false);
    }
    void Confirm(string title,string message,string yes,Action confirm){
        var m=Popup("CONFIRM",title,255);
        Info(m,message,85);
        Footer(m,yes,delegate{Dismiss();confirm();});
    }
    void Settings(){
        var m=Popup("SETTINGS","设置",486,516);
        settingsOpen=true;
        m.T("桌面悬浮窗",26,86,130,16,p.Ink,true);
        m.T((QuickEnabled?"已显示":"已隐藏")+"    /    "+QuickFace.Names[PreferredStyle],26,115,210,13,p.Muted);
        m.Btn("样式自定义",236,90,137,42,QuickStyles,p.Ink,p.Panel);
        m.Btn(QuickEnabled?"隐藏":"显示",381,90,109,42,delegate{
            Dismiss();ChooseQuick(QuickEnabled?0:PreferredStyle);
        },QuickEnabled?p.Chip:Palette.Signal,QuickEnabled?p.Ink:Palette.Black);
        m.Box(26,158,464,1,p.Line);
        m.T("窗口拦截",26,180,160,16,p.Ink,true);
        Info(m,"切到受限应用时会遮住窗口并尝试最小化，不会关闭应用或屏蔽通知。试跑只预览动画。",212);
        Info(m,"专注中或显示悬浮窗时，关闭主窗口会收至托盘。退出程序后停止拦截。",266);
        m.Box(26,319,464,1,p.Line);
        m.T("FocusLock",26,340,135,16,p.Ink,true,false,true);
        m.T("v"+Updates.Current,26,365,138,13,p.Muted,false,false,true);
        m.Btn("打开本地数据目录",164,340,180,42,delegate{
            Process.Start("explorer.exe","\""+Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"FocusLock")+"\"");
        });
        m.Btn("检查更新",352,340,138,42,CheckUpdates,p.Ink,p.Panel).ToolTip="从 GitHub 查询最新正式版";
        Footer(m,"完成",Dismiss,false);
    }
    void ModeHelp(){
        var m=Popup("LOCK MODES","锁定模式",365);
        for(int i=0;i<3;i++)Info(m,Modes[i]+"    /    "+Tips[i],83+i*52);
        Info(m,"紧急情况下可以从托盘退出，解除全部限制。",242,13);
        Footer(m,"知道了",Dismiss,false);
    }
    void StopDialog(){
        if(Active==null)return;
        int mode=Active.Trial?0:Current.Mode;
        if(mode==0){Confirm("提前结束专注？","本轮会记录为提前结束。","确认结束",delegate{End("主动结束");});return;}
        bool strict=mode==2;
        var m=Popup("END SESSION",strict?"紧急解锁":"提前结束专注？",320);
        Info(m,strict?"输入“解锁”确认结束，立即解除本轮限制。":"请写下原因，等待 60 秒后可结束本轮。",82);
        var reason=Field(m,strict?"输入“解锁”":"结束原因","",126,100);
        long until=Round.Now+(strict?0:60000);
        var confirm=Footer(m,strict?"确认解锁":"确认结束",delegate{
            if(Round.Now>=until&&Active!=null)End(strict?"紧急解锁":reason.Text.Trim());
        });
        waitTick=delegate{
            int remain=Math.Max(0,(int)Math.Ceiling((until-Round.Now)/1000.0));
            confirm.IsEnabled=remain==0&&(strict?reason.Text.Trim()=="解锁":reason.Text.Trim().Length>0);
            if(!strict)((TextBlock)((Surface)confirm.Content).Children[1]).Text=remain>0?"确认结束 ("+remain+"s)":"确认结束";
        };
        waitTick();reason.Focus();
    }
    void SetTime(int minutes){
        if(Active!=null)return;
        if(minutes>0){Current.Minutes=minutes;SaveDraw();return;}
        var m=Popup("DURATION","自定义时长",275);
        var field=Field(m,"专注时长（1–180 分钟）",Current.Minutes.ToString(),96,3);
        var ok=Footer(m,"确定",delegate{Current.Minutes=Int32.Parse(field.Text);SaveDraw();});
        field.TextChanged+=delegate{int n;ok.IsEnabled=Int32.TryParse(field.Text,out n)&&n>=1&&n<=180;};
        field.Focus();field.SelectAll();
    }
    void EditPlan(bool edit){
        var m=Popup("PROFILE",edit?"编辑方案":"新增方案",380);
        var name=Field(m,"方案名称",edit?Current.Name:"",81,12);
        var time=Field(m,"专注时长（1–180 分钟）",Current.Minutes.ToString(),171,3);
        var msg=Info(m,edit?"":"沿用当前方案的应用清单和模式。",256,13);
        if(edit&&state.Plans.Count>1)m.Btn("删除",26,308,85,43,delegate{
            Confirm("删除当前方案？","历史记录会保留。","删除",delegate{state.Plans.RemoveAt(state.Selected);state.Selected=0;SaveDraw();});
        },p.Chip,p.Red);
        Footer(m,"保存",delegate{
            int n;
            if(name.Text.Trim().Length==0||state.Plans.Any(t=>(!edit||t!=Current)&&t.Name==name.Text.Trim())){
                msg.Text="请填写不重复的方案名称。";return;
            }
            if(!Int32.TryParse(time.Text,out n)||n<1||n>180){msg.Text="时长应为 1 至 180 分钟的整数。";return;}
            if(!edit){state.Plans.Add(new Plan("",n,Current.Mode,Current.Files));state.Selected=state.Plans.Count-1;}
            Current.Name=name.Text.Trim();Current.Minutes=n;SaveDraw();
        });
        name.Focus();
    }
    void Picker(string title,List<string> names,List<string> notes,Action<int> selected,bool sheet=false){
        var m=Popup(sheet?"SIMULATION":"SELECT",title,sheet?510:462,560);
        if(sheet){
            m.VerticalAlignment=VerticalAlignment.Bottom;
            m.Clip=Geometry.Parse("M30,0 H560 V510 H0 V30 Z");
            m.Box(0,0,560,19,p.Panel);
            m.Stripe(24,0,536,17,p.Ink);
            m.Box(260,7,40,4,p.Ink);
            Info(m,"仅预览锁定效果，不会启动这些应用。",78);
            if(SystemParameters.ClientAreaAnimation){
                var slide=new TranslateTransform();m.RenderTransform=slide;
                slide.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(510,0,TimeSpan.FromMilliseconds(380)){
                    EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}});
            }
        }
        var rows=new Surface(p,480,Math.Max(145,names.Count*57));
        for(int i=0;i<names.Count;i++){
            int index=i;
            var row=new Surface(p,480,56,p.Panel);
            row.Box(0,0,480,1,p.Line);
            if(sheet){
                int icon=Array.IndexOf(new[]{"Weixin.exe","QQ.exe","bilibili.exe","Douyin.exe","steam.exe"},state.Apps[i].File);
                row.Icon(icon.ToString(),10,15,25,25);
                row.T(names[i],56,16,292,15,p.Ink,true);
                row.T(notes[i],380,18,64,13,p.Muted);
            }else{
                row.T(names[i],11,7,422,15,p.Ink,true);
                row.T(notes[i],11,30,435,12,p.Muted);
            }
            row.T("〉",451,16,29,18,p.Ink,true);
            var b=rows.Hot(row,0,i*57,names[i],delegate{Dismiss();selected(index);});b.ToolTip=notes[i];Hover(b,row);
        }
        if(names.Count==0)rows.T("当前没有可选的应用。",10,30,438,15,p.Muted);
        Scroll(m,rows,26,sheet?120:83,508,288);
        Footer(m,"取消",Dismiss,false);
    }
    void ChoosePlan(){
        Picker("切换方案",state.Plans.Select(q=>q.Name).ToList(),state.Plans.Select(q=>q.Minutes+" 分钟 / "+Modes[q.Mode]).ToList(),i=>{state.Selected=i;SaveDraw();});
    }
    internal void PreviewPicker(){
        var items=state.Apps.ToList();
        Picker("预览锁定动画",items.Select(a=>a.Name).ToList(),items.Select(a=>Current.Files.Contains(a.File)?"受限":"允许").ToList(),i=>Example(items[i]),true);
    }
    void PickFile(){
        var file=new OpenFileDialog{Title="选择应用",Filter="Windows 应用 (*.exe)|*.exe",CheckFileExists=true};
        if(file.ShowDialog(this)==true)AddFile(file.FileName);
    }
    void PickRunning(){
        var files=new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var process in Process.GetProcesses()){
            using(process){
                try{
                    if(process.MainWindowHandle==IntPtr.Zero)continue;
                    string path=Win.Image((uint)process.Id);
                    if(Win.AllowedTarget(path))files.Add(path);
                }catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
            }
        }
        var paths=files.OrderBy(x=>Path.GetFileName(x)).ToList();
        Picker("选择运行中的应用",paths.Select(x=>Path.GetFileNameWithoutExtension(x)).ToList(),paths,i=>AddFile(paths[i]));
    }
    internal void AddFile(string file){
        if(!Win.AllowedTarget(file)){Notice("无法添加","请选择普通桌面应用。系统目录和 FocusLock 自身不能加入限制清单。");return;}
        var existing=state.Apps.FirstOrDefault(t=>t.Matches(file));
        if(existing!=null){
            if(!Current.Files.Contains(existing.File))Current.Files.Add(existing.File);
            SaveDraw();Notice("已启用 "+existing.Name,"当前方案已启用该应用。若需要限定具体路径，可先移除预设应用，再选择 EXE。");return;
        }
        var m=Popup("ADD APPLICATION","添加应用",335,546);
        var name=Field(m,"应用名称",Path.GetFileNameWithoutExtension(file),90,26);
        m.T(file,26,176,492,13,p.Muted).ToolTip=file;
        Info(m,"只限制此路径的应用，添加后在当前方案中启用。",212,13);
        Footer(m,"添加",delegate{
            if(name.Text.Trim().Length==0){name.Focus();return;}
            state.Apps.Add(new Target(name.Text.Trim(),file));Current.Files.Add(file);listOffset=state.Apps.Count*69;
            SaveDraw();
        });
    }
 }
}
