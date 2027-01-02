using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Automation;
using System.Windows.Documents;

namespace FocusLock {
 partial class Dashboard {
    readonly Grid root=new Grid();
    readonly Viewbox pageView=new Viewbox{Stretch=Stretch.Uniform};
    Surface screen;
    Palette p;
    Dial dial;
    TextBlock clock;
    TextBlock[] figures;
    internal int page;
    int filter;
    double listOffset,planOffset;
    TextBlock runningLabel;
    static readonly string[] Pages={"专注台","限制清单","专注记录"},English={"CONSOLE","BLOCKLIST","HISTORY"};
    static readonly string[] Tips={"拦截后等待 15 秒，可放行当前窗口一次。","提前结束需等待 60 秒并填写原因。","拦截受限应用，仅允许紧急解锁。"};
    internal void Draw(bool intro,int animate=-1){
        FinishStartup();
        if(intro&&SystemParameters.ClientAreaAnimation)startup=new StartupUnlock();
        if(overlay!=null)Dismiss();
        SyncQuick();
        p=new Palette(state.Dark);
        p.ApplyScrollbars(Application.Current.Resources);
        Background=p.Paper;
        screen=new Surface(p,1280,800,p.Paper){ClipToBounds=true};
        screen.Put(new Image{Source=Art.Contours(p.Ink),Width=760,Height=570,Opacity=state.Dark?.045:.08},665,-80)
            .OpacityMask=new RadialGradientBrush(Colors.White,Colors.Transparent);
        var bar=screen.Sub(0,3,1280,61,Palette.Black);
        for(int i=0;i<3;i++)screen.Box(i*1280.0/3,0,428,3,i==0?Palette.ColorOf("FF00F0"):i==1?Palette.Signal:Palette.ColorOf("00FFA2"));
        var logo=bar.Sub(40,12,37,37,Palette.Signal);logo.Clip=Surface.Cut(37,37,0,8);
        logo.Put(new Path{Fill=Palette.Black,Data=Geometry.Parse("M6 5H33L28 12H13V17L16 14H27L22 21H13V27L6 33Z M15 23H22L15 32Z")},0,0);
        bar.T("FOCUSLOCK",88,16,154,19,Palette.White,true,false,true);
        for(int i=0;i<3;i++){
            int n=i;
            var tab=new Surface(p,126,61,Brushes.Transparent);
            var baseColor=Palette.ColorOf("C7C7C7");
            tab.T(Pages[i],22,9,98,15,baseColor,true);
            tab.T(English[i],22,33,100,10,baseColor,false,false,true);
            if(i==page){
                var yellow=tab.Sub(0,0,126,61,Palette.Signal);yellow.Clip=Surface.Cut(126,61,0,13);
                yellow.T(Pages[i],22,9,98,15,Palette.Black,true);
                yellow.T(English[i],22,33,100,10,Palette.Black,false,false,true);
                if(animate==i)Surface.Reveal(tab,126,61,330);
            }
            var button=bar.Hot(tab,250+i*126,0,Pages[i],delegate{if(page!=n){page=n;listOffset=0;Draw(false,n);}});
            if(n!=page){
                var line=tab.Box(0,58,126,3,Palette.Signal);
                var scale=new ScaleTransform(0,1);line.RenderTransform=scale;
                button.MouseEnter+=delegate{Surface.Animate(scale,ScaleTransform.ScaleXProperty,scale.ScaleX,1,200);};
                button.MouseLeave+=delegate{Surface.Animate(scale,ScaleTransform.ScaleXProperty,scale.ScaleX,0,150);};
            }
        }
        clock=bar.T(DateTime.Now.ToString("yyyy.MM.dd    HH:mm:ss"),852,20,226,14,Palette.White,false,true,true);
        foreach(string key in new[]{state.Dark?"sun":"moon","settings"}){
            string k=key;
            var tile=new Surface(p,46,44,Brushes.Transparent);
            tile.Icon(k,12,11,22,22,Palette.White);
            var b=bar.Hot(tile,k=="settings"?1198:1144,8,k=="settings"?"设置":"切换主题",delegate{
                if(k=="settings")Settings();
                else{state.Dark=!state.Dark;SaveDraw();}
            });
            b.MouseEnter+=delegate{tile.Background=Palette.ColorOf("343434");};
            b.MouseLeave+=delegate{tile.Background=Brushes.Transparent;};
        }
        string headline=page==0?"专注控制台":Pages[page];
        screen.T("//  "+(page==0?"FOCUS CONSOLE":English[page]),40,84,230,11,p.Muted,false,false,true);
        screen.T(headline,40,99,217,31,p.Ink,true);
        screen.Box(240,107,11,11,p.Ink);
        screen.Stripe(251,107,787,11,p.Ink);
        if(Active==null)screen.Btn("15 秒试跑    →",1060,91,180,42,delegate{page=0;Start(true);},p.Ink,p.Panel);
        else {
            var status=screen.Btn("",1060,91,180,42,delegate{page=0;Draw(false);},Palette.Signal,Palette.Black);
            AutomationProperties.SetName(status,"返回计时");
            runningLabel=(TextBlock)((Surface)status.Content).Children[1];
            SetRunningLabel();
        }
        dial=null;figures=null;
        if(page==0)ConsolePage(intro);
        if(page==1)AppPage();
        if(page==2)HistoryPage();
        lastSecond=0;
        // Keep closing dialogs in the visual tree until their exit finishes.
        if(pageView.Parent==null)root.Children.Insert(0,pageView);
        pageView.Child=screen;
        if(startup!=null)AttachStartup();
    }
    void SaveDraw(){db.Save();Draw(false);}
    void SetRunningLabel(){
        if(Active!=null&&runningLabel!=null)
            runningLabel.Text=(Active.Trial?"试跑中    ":"专注中    ")+Format(Active.Left);
    }
    void ConsolePage(bool intro){
        bool busy=Active!=null;
        var plans=screen.Panel(40,160,342,286);
        plans.Title("PROFILES","专注方案");
        if(!busy)plans.Btn("＋",278,19,43,38,delegate{EditPlan(false);},p.Panel,p.Ink,22).ToolTip="新增方案";
        var rows=new Surface(p,290,Math.Max(186,state.Plans.Count*62));
        for(int i=0;i<state.Plans.Count;i++){
            int index=i;var plan=state.Plans[i];bool chosen=state.Selected==i;
            var fg=chosen?Palette.Black:p.Ink;
            var row=new Surface(p,290,61,chosen?Palette.Signal:p.Panel);
            row.Clip=Surface.Cut(290,61,0,10);
            row.Icon(i==0?"book":i==1?"code":i==2?"pen":"clock",14,20,22,22,fg);
            row.T(plan.Name,52,19,138,15,fg,true);
            row.T(plan.Minutes.ToString("00")+" MIN",186,18,90,15,fg,true,false,true).TextAlignment=TextAlignment.Right;
            if(i>0)rows.Box(0,62*i-1,290,1,p.Line);
            var b=rows.Hot(row,0,i*62,plan.Name,delegate{state.Selected=index;SaveDraw();});
            b.IsEnabled=!busy;
            if(!chosen)Hover(b,row);
        }
        var scroll=Scroll(plans,rows,20,74,316,186);
        scroll.ScrollToVerticalOffset(Math.Max(0,state.Selected-2)*62);
        var modes=screen.Panel(40,466,342,202,1);
        modes.Title("LOCK MODE","锁定模式");
        modes.Btn("？",263,22,40,34,ModeHelp,p.Panel,p.Muted,17);
        modes.Box(21,83,300,47,p.Ink);
        for(int i=0;i<3;i++){
            int index=i;bool cur=Current.Mode==index;
            modes.Btn(Modes[i],22+index*99.4,84,99.4,45,delegate{Current.Mode=index;SaveDraw();},
                cur?p.Ink:p.Panel,cur?p.Panel:p.Ink,14,false).IsEnabled=!busy;
        }
        modes.T(busy&&Active.Trial?"试跑仅预览动画，不会拦截本机应用。":Tips[Current.Mode],22,149,300,13,p.Muted).TextWrapping=TextWrapping.Wrap;
        screen.Box(382,380,40,1,p.Ink);screen.Box(857,380,41,1,p.Ink);
        screen.Box(415,377,7,7,p.Ink);screen.Box(858,377,7,7,p.Ink);
        dial=screen.Put(new Dial(p,Current,Active,SetTime,intro),420,160);
        screen.Btn(!busy?"▶     开始专注        〉〉":Active.Trial?"■    结束试跑":Current.Mode==2?"■    紧急解锁":"■    提前结束",
            462,614,356,54,delegate{
                if(Active==null)Start(false);else if(Active.Trial)End("结束试跑");else StopDialog();
            },p.Ink,p.Panel,18);
        var right=screen.Panel(898,160,342,508,2,true);
        right.Title("BLOCKED APPS","限制应用");
        right.T(Current.Files.Count.ToString("00")+" / "+state.Apps.Count.ToString("00"),122,38,105,15,p.Muted,true,false,true);
        right.Btn("管理  →",244,24,76,35,delegate{page=1;listOffset=0;Draw(false,1);});
        var apps=new Surface(p,290,state.Apps.Count*69);
        for(int i=0;i<state.Apps.Count;i++)AppRow(apps,i,false);
        var view=Scroll(right,apps,21,79,312,345);view.ScrollToVerticalOffset(planOffset);
        view.ScrollChanged+=delegate{planOffset=view.VerticalOffset;};
        right.Btn("预览锁定动画",30,443,290,44,PreviewPicker);
        Summary(689);
    }
    void Hover(Button b,Surface row){
        var bar=row.Box(0,0,4,row.Height,p.Ink);
        var scale=new ScaleTransform(1,0);bar.RenderTransform=scale;
        b.MouseEnter+=delegate{row.Background=p.Paper;Surface.Animate(scale,ScaleTransform.ScaleYProperty,scale.ScaleY,1,180);};
        b.MouseLeave+=delegate{row.Background=p.Panel;Surface.Animate(scale,ScaleTransform.ScaleYProperty,scale.ScaleY,0,130);};
    }
    static ScrollViewer Scroll(Surface parent,Surface inner,double x,double y,double w,double h){
        inner.HorizontalAlignment=HorizontalAlignment.Left;inner.VerticalAlignment=VerticalAlignment.Top;
        return parent.Put(new ScrollViewer{Width=w,Height=h,Content=inner,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Focusable=false,HorizontalContentAlignment=HorizontalAlignment.Left},x,y);
    }
    void AppRow(Surface rows,int i,bool wide){
        Target a=state.Apps[i];bool on=Current.Files.Contains(a.File);
        double w=wide?925:290,y=i*69;
        var r=new Surface(p,w,69,p.Panel);
        r.Box(0,0,w,1,p.Line);
        int num=Array.IndexOf(new[]{"Weixin.exe","QQ.exe","bilibili.exe","Douyin.exe","steam.exe"},a.File);
        r.Icon(num.ToString(),11,20,29,29);
        r.T(a.Name,54,12,w-120,15,p.Ink,true);
        r.T(a.File,54,36,w-120,12,p.Muted,false,false,true);
        var sw=r.Sub(w-53,22,48,26,on?Palette.Signal:p.Chip);
        sw.Box(on?25:3,3,20,20,on?Palette.Black:p.Panel);
        var b=rows.Hot(r,0,y,"限制 "+a.Name,delegate{
            if(on)Current.Files.Remove(a.File);else Current.Files.Add(a.File);
            SaveDraw();
        });
        b.ToolTip=a.File;b.IsEnabled=Active==null;
        if(!on||wide)Hover(b,r);
        if(wide){
            rows.Btn("预览",945,y+16,78,37,delegate{Example(a);});
            rows.Btn("移除",1034,y+16,78,37,delegate{
                Confirm("移除 "+a.Name+"？","将从所有方案中移除该应用，不会卸载软件。","移除",delegate{
                    foreach(var q in state.Plans)q.Files.Remove(a.File);state.Apps.Remove(a);SaveDraw();
                });
            },p.Chip,p.Red).IsEnabled=Active==null;
        }
    }
    void Summary(int y){
        var panel=screen.Panel(40,y,1200,105,-1);
        panel.Title("TODAY","今日概览",22,29);
        panel.Icon("land",688,0,512,105);
        figures=new TextBlock[3];
        for(int i=0;i<3;i++){
            double x=148+172*i;
            panel.Box(x,21,1,63,p.Line);
            figures[i]=panel.T("",x+27,11,146,29,p.Ink,true,false,true);
            panel.T(new[]{"专注时长","完成专注","拦截次数"}[i],x+29,61,130,13,p.Muted);
        }
        RefreshStats();
    }
    void RefreshStats(){
        if(figures==null)return;
        var today=db.History.Where(r=>r.LocalStart().Date==DateTime.Today&&!r.Trial).ToArray();
        var now=Active!=null&&!Active.Trial?Active:null;
        int total=today.Sum(r=>r.Spent)+(now==null?0:now.Elapsed());
        bool seconds=total<60&&total>0;
        int[] values={seconds?total:total/60,today.Count(r=>r.Done),today.Sum(r=>r.Hits)+(now==null?0:now.Hits)};
        for(int i=0;i<3;i++){
            string unit=i==0?(seconds?"秒":"分钟"):"次";
            string text=values[i].ToString("00");
            if(figures[i].Text==text+" "+unit)continue;
            figures[i].Text=text;
            figures[i].Inlines.Add(new Run(" "+unit){FontFamily=Surface.Chinese,FontSize=13,FontWeight=FontWeights.Bold});
        }
    }
    void AppPage(){
        var a=screen.Panel(40,160,1200,620,-1);
        a.Title("PROFILE",Current.Name);
        a.Btn("切换方案",365,24,130,41,ChoosePlan).IsEnabled=Active==null;
        a.Btn("编辑方案",508,24,130,41,delegate{EditPlan(true);}).IsEnabled=Active==null;
        a.Btn("从运行中选择",815,24,169,41,PickRunning).IsEnabled=Active==null;
        a.Btn("＋  选择 EXE",998,24,165,41,PickFile,p.Ink,p.Panel).IsEnabled=Active==null;
        a.T(Active==null?"开关只影响当前方案。自选应用按完整路径匹配，预设应用按文件名匹配。":"本轮结束后可修改清单。",23,82,1100,14,p.Muted);
        var rows=new Surface(p,1124,Math.Max(100,state.Apps.Count*69));
        for(int i=0;i<state.Apps.Count;i++)AppRow(rows,i,true);
        if(state.Apps.Count==0)rows.T("请选择需要限制的应用。",0,30,1100,18,p.Muted,false,true);
        var view=Scroll(a,rows,25,120,1150,477);
        view.ScrollToVerticalOffset(listOffset);view.ScrollChanged+=delegate{listOffset=view.VerticalOffset;};
    }
    void HistoryPage(){
        Summary(160);
        var a=screen.Panel(40,285,1200,495,-1);
        a.Title("SESSIONS","专注明细");
        for(int i=0;i<3;i++){
            int f=i;
            a.Btn(new[]{"全部","已完成","提前结束"}[i],797+125*i,25,116,38,delegate{filter=f;Draw(false);},f==filter?Palette.Signal:p.Chip,f==filter?Palette.Black:p.Ink);
        }
        var log=db.History.Where(r=>filter==0||r.Done==(filter==1)).ToList();
        var rows=new Surface(p,1125,Math.Max(150,log.Count*60));
        for(int i=0;i<log.Count;i++){
            Round r=log[i];int top=60*i;rows.Box(0,top,1120,1,p.Line);
            rows.T(r.LocalStart().ToString("yyyy.MM.dd   HH:mm"),5,19+top,215,14,p.Muted,false,false,true);
            rows.T(r.Name+(r.Trial?" / 试跑":""),236,18+top,260,15,p.Ink,true);
            rows.T(Format(r.Spent),505,17+top,140,17,p.Ink,true,false,true);
            rows.T("拦截 "+r.Hits+" 次",655,18+top,124,14);
            rows.T(r.Done?"已完成":"提前结束",795,18+top,110,14,p.Ink,true);
            rows.T(r.Reason??"",915,18+top,200,13,p.Muted).ToolTip=r.Reason;
        }
        if(log.Count==0){rows.Stripe(0,60,354,15,p.Muted);rows.Stripe(765,60,354,15,p.Muted);rows.T("专注结束后，记录会显示在这里。",355,52,410,17,p.Muted,true,true);}
        Scroll(a,rows,24,89,1150,383);
    }
 }
}
