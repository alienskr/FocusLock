using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace FocusLock {
 class Dial : Surface {
    public static readonly int[] Times={45,60,90,0,15,25};
    readonly TextBlock reading,end;
    readonly Path progress;
    static Point Polar(double r,double a){
        a*=Math.PI/180;return new Point(220+r*Math.Sin(a),220-r*Math.Cos(a));
    }
    static Geometry Sector(double mid){
        double a=mid-28.8,b=mid+28.8;
        var g=new StreamGeometry();
        using(var c=g.Open()){
            c.BeginFigure(Polar(210,a),true,true);
            c.ArcTo(Polar(210,b),new Size(210,210),0,false,SweepDirection.Clockwise,true,false);
            c.LineTo(Polar(166,b),true,false);
            c.ArcTo(Polar(166,a),new Size(166,166),0,false,SweepDirection.Counterclockwise,true,false);
        }
        return g;
    }
    public Dial(Palette p,Plan plan,Round round,Action<int> select,bool intro):base(p,440,440){
        bool trial=round!=null&&round.Trial;
        Put(new Ellipse{Width=434,Height=434,Stroke=p.Muted,StrokeDashArray=new DoubleCollection{1,6}},3,3);
        Put(new Ellipse{Width=320,Height=320,Fill=p.Paper},60,60);
        Put(new Ellipse{Width=274,Height=274,Stroke=p.Line,StrokeThickness=4},83,83);
        progress=Put(new Path{Stroke=P.Ink,StrokeThickness=4},0,0);
        for(int i=0;i<120;i++){
            var pt=Polar(158,i*3);var endPt=Polar(i%10==0?144:152,i*3);
            Put(new Line{X1=pt.X,Y1=pt.Y,X2=endPt.X,Y2=endPt.Y,Stroke=P.Ink,Opacity=i%10==0?1:.55,StrokeThickness=i%10==0?2:1},0,0);
        }
        int chosen=Array.IndexOf(Times,plan.Minutes);if(chosen<0||trial)chosen=3;
        for(int j=0;j<6;j++){
            int index=j,min=Times[j];bool here=chosen==j;
            Brush fg=here?p.Panel:p.Ink;
            var pt=Polar(188,60*j);
            var arc=Put(new Path{Data=Sector(60*j),Fill=here?p.Ink:p.Panel,Stroke=P.Ink,StrokeThickness=1.15},0,0);
            var num=T(min==0?"自定义":min.ToString(),pt.X-43,pt.Y-(min==0?15:19),86,min==0?15:22,fg,true,true,min!=0);
            var unit=T(min==0?"CUSTOM":"M I N",pt.X-40,pt.Y+5,80,9,fg,true,true,true);
            num.IsHitTestVisible=unit.IsHitTestVisible=false;
            Brush pinColor=p.Ink==Palette.White?Palette.Black:Palette.Signal;
            Rectangle pin=null;
            if(here){
                var q=Polar(196,j*60+19);
                pin=Box(q.X-4,q.Y-4,8,8,pinColor);
                pin.IsHitTestVisible=false;
                pin.RenderTransform=new RotateTransform(j*60+19,4,4);
            }
            if(intro&&SystemParameters.ClientAreaAnimation){
                var move=new TranslateTransform();arc.RenderTransform=num.RenderTransform=unit.RenderTransform=move;
                if(pin!=null)pin.RenderTransform=new TransformGroup{Children={pin.RenderTransform,move}};
                Animate(move,TranslateTransform.XProperty,(220-pt.X)*.095,0,320,j*45);
                Animate(move,TranslateTransform.YProperty,(220-pt.Y)*.095,0,320,j*45);
            }
            if(round==null){
                arc.Cursor=System.Windows.Input.Cursors.Hand;
                arc.MouseEnter+=delegate{arc.Fill=Palette.Signal;num.Foreground=unit.Foreground=Palette.Black;if(pin!=null)pin.Fill=Palette.Black;};
                arc.MouseLeave+=delegate{arc.Fill=here?p.Ink:p.Panel;num.Foreground=unit.Foreground=fg;if(pin!=null)pin.Fill=pinColor;};
                arc.MouseLeftButtonUp+=delegate{select(Times[index]);};
                // Keyboard-accessible button over the label; the entire arc remains pointer-active.
                var a=new Surface(p,72,38,Brushes.Transparent);
                var hot=Hot(a,pt.X-36,pt.Y-19,min==0?"自定义时长":min+" 分钟",()=>select(min));
                hot.IsHitTestVisible=false;
                hot.GotKeyboardFocus+=delegate{arc.StrokeThickness=3;};
                hot.LostKeyboardFocus+=delegate{arc.StrokeThickness=1;};
            }
        }
        var badge=Sub(175,144,90,28,Palette.Signal);
        badge.Icon(round==null?"unlock":"lock",10,6,16,16,Palette.Black);
        badge.T(round==null?"待启动":trial?"试跑中":"专注中",31,4,58,14,Palette.Black,true);
        reading=T("",61,163,318,72,p.Ink,true,true,true);
        end=T("",75,265,290,15,p.Muted,true,true);
        Update(plan,round);
    }
    public void Update(Plan plan,Round r){
        int s=r!=null?r.Left:plan.Minutes*60;
        reading.FontSize=s>=6000?58:72;
        reading.Text=Dashboard.Format(s);
        var eta=DateTime.Now.AddSeconds(s);
        end.Text="预计结束   "+(eta.Date>DateTime.Today?"明天 ":"")+eta.ToString(r!=null&&r.Trial?"HH:mm:ss":"HH:mm");
        if(r==null)return;
        double angle=Math.Max(.001,Math.Min(359.999,360.0*(Round.Now-r.Start)/(r.End-r.Start)));
        var g=new StreamGeometry();
        using(var c=g.Open()){
            c.BeginFigure(Polar(137,0),false,false);
            c.ArcTo(Polar(137,angle),new Size(137,137),0,angle>180,SweepDirection.Clockwise,true,false);
        }
        progress.Data=g;
    }
 }
}
