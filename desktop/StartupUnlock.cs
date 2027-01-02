using System;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace FocusLock {
 partial class Dashboard {
    StartupUnlock startup;
    void AttachStartup(){
        root.Children.Add(startup);
        ContentRendered+=PlayStartup;
        IsVisibleChanged+=StartupVisibility;
        PreviewKeyDown+=StartupKey;
        startup.MouseLeftButtonUp+=delegate(object sender,MouseButtonEventArgs e){
            e.Handled=true;
            FinishStartup();
        };
    }
    void PlayStartup(object sender,EventArgs e){
        ContentRendered-=PlayStartup;
        if(startup==null)return;
        if(!SystemParameters.ClientAreaAnimation){FinishStartup();return;}
        var motion=new DoubleAnimation(0,StartupUnlock.Duration,TimeSpan.FromMilliseconds(StartupUnlock.Duration));
        motion.Completed+=delegate{FinishStartup();};
        startup.BeginAnimation(StartupUnlock.TimeProperty,motion);
    }
    void StartupKey(object sender,KeyEventArgs e){
        if(e.Key==Key.Escape||e.Key==Key.Space||e.Key==Key.Enter)e.Handled=true;
        else if(e.Key!=Key.Tab)return;
        FinishStartup();
    }
    void StartupVisibility(object sender,DependencyPropertyChangedEventArgs e){
        if(!IsVisible)FinishStartup();
    }
    void FinishStartup(){
        if(startup==null)return;
        ContentRendered-=PlayStartup;
        IsVisibleChanged-=StartupVisibility;
        PreviewKeyDown-=StartupKey;
        startup.BeginAnimation(StartupUnlock.TimeProperty,null);
        root.Children.Remove(startup);
        startup=null;
        SyncQuick();
    }
 }
 // Transparent WPF overlay. The live dashboard is already laid out underneath.
 sealed class StartupUnlock : FrameworkElement {
    public const double Duration=1000;
    public static readonly DependencyProperty TimeProperty=DependencyProperty.Register(
        "Time",typeof(double),typeof(StartupUnlock),new FrameworkPropertyMetadata(0.0,FrameworkPropertyMetadataOptions.AffectsRender));
    public double Time {get{return (double)GetValue(TimeProperty);} set{SetValue(TimeProperty,value);}}
    static readonly Brush Paper=Palette.ColorOf("080A0A"),White=Palette.ColorOf("F6F6F4"),Yellow=Palette.Signal;
    static readonly KeySpline Snap=new KeySpline(.16,1,.3,1),Mech=new KeySpline(.7,0,.2,1),Ease=new KeySpline(.2,.7,.1,1);
    static readonly Geometry ClearTypeBand=Geometry.Parse("M-1250 -850H1250V-11H-1250Z M-1250 83H1250V850H-1250Z");
    static readonly Geometry Pointer=Geometry.Parse("M0 0L11 -5.5V5.5Z");
    static readonly Geometry Hole=Geometry.Parse("M-3.6 1a7.6 7.6 0 1 1 7.2 0V12H-3.6Z");
    static readonly Geometry Emblem=Geometry.Parse("M-26 -27H28L18 -13H-12V-3L-6 -9H16L6 5H-12V17L-26 29Z M-8 9H6L-8 27Z");
    static readonly Pen GridPen=new Pen(Palette.ColorOf("151818"),1),GuidePen=new Pen(Yellow,3.8),
        Thin=new Pen(Palette.ColorOf("979B99"),1.4),Outline=new Pen(Paper,26),Metal=new Pen(Yellow,10);
    readonly Geometry title,status;
    readonly DrawingBrush raster;
    public StartupUnlock(){
        ClipToBounds=true;
        title=Glyph("FOCUSLOCK",Surface.Heavy,65);
        status=Glyph("U N L O C K E D",Surface.Wide,15);
        raster=new DrawingBrush(new GeometryDrawing(Brushes.Black,null,new RectangleGeometry(new Rect(0,0,4,1.5)))){
            ViewportUnits=BrushMappingMode.Absolute,ViewboxUnits=BrushMappingMode.Absolute,TileMode=TileMode.Tile,
            Viewport=new Rect(0,0,4,4),Viewbox=new Rect(0,0,4,4)};
        raster.Freeze();
    }
    static Geometry Glyph(string word,FontFamily font,double size){
        return new FormattedText(word,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,
            new Typeface(font,FontStyles.Normal,FontWeights.Normal,FontStretches.Normal),size,White,1).BuildGeometry(new Point());
    }
    static void Label(DrawingContext d,Geometry g,double y,double width,double height,double skew=0){
        var b=g.Bounds;double sx=width/b.Width,sy=height/b.Height;
        double midY=b.Y+b.Height/2;
        d.PushTransform(new MatrixTransform(sx,0,skew,sy,-(b.X+b.Width/2)*sx-skew*midY,y-midY*sy));
        d.DrawGeometry(White,null,g);d.Pop();
    }
    double P(double start,double duration,KeySpline spline=null){
        double u=(Time-start)/duration;
        return u<=0?0:u>=1?1:spline==null?u:spline.GetSplineProgress(u);
    }
    static readonly Geometry Hex=Geometry.Parse("M0 -224L194 -112V112L0 224L-194 112V-112Z");
    static readonly Geometry Corner=Geometry.Parse("M-18 -228L0 -238L18 -228");
    static readonly Pen[] ShellPens=HexPens();
    static Pen[] HexPens(){
        var set=new Pen[8];
        for(int i=0;i<8;i++)set[i]=new Pen(White,i==0?2.15:1.25+.085*i);
        return set;
    }
    void Hexagon(DrawingContext d){
        // The outer frame seats first. A small angular offset between ribs
        // opens into a fan as the innermost hexagon releases the others.
        for(int i=7;i>=0;i--){
            double enter=P(12+18*i,285,Ease),exit=P(506+14*(7-i),330,Mech);
            if(enter==0||exit>=1)continue;
            double scale=(1-i*.049)*(1+(.33+.034*i)*(1-enter)+exit*(1.7+i*.11));
            double a=2.65*i+(1-enter)*(16+1.8*i)-exit*(26+2.25*i);
            d.PushOpacity((1-i*.105)*Math.Min(1,enter*1.7)*(1-exit));
            d.PushTransform(new MatrixTransform(scale,0,0,scale,0,0));
            d.PushTransform(new RotateTransform(a));
            d.DrawGeometry(null,ShellPens[i],Hex);
            if(i==0){
                double set=P(95,224,Mech);
                d.PushOpacity(set);
                for(int j=0;j<6;j++){
                    d.PushTransform(new RotateTransform(j*60));
                    d.PushTransform(new TranslateTransform(0,-22*(1-set)));
                    d.DrawGeometry(null,GuidePen,Corner);
                    d.Pop();d.Pop();
                }
                d.Pop();
            }
            d.Pop();d.Pop();d.Pop();
        }
    }

    void Frame(DrawingContext d){
        d.PushClip(ClearTypeBand);
        d.PushTransform(new TranslateTransform(0,15));
        Hexagon(d);
        d.Pop();d.Pop();
    }
    void Latch(DrawingContext d){
        double lift=P(212,136,Mech),turn=P(286,159,Mech),fold=P(476,124,Mech);
        d.PushOpacity(P(68,105,Ease)*(1-P(675,80,Mech)));
        double h=25+12*fold;
        var casing=Surface.Cut(74,h*2,0,10+5*fold);
        d.PushTransform(new TranslateTransform(-37,-43-12*fold-h));
        d.DrawGeometry(Paper,new Pen(Paper,12){LineJoin=PenLineJoin.Round},casing);
        d.Pop();
        // The left post remains anchored while the free end turns in depth.
        double dx=23*Math.Cos(Math.PI*turn),dy=-4*Math.Sin(Math.PI*turn);
        double mid=-23+dx,end=mid+dx,top=-76-32*lift+40*fold;
        const double k=.55228475;
        var bow=new StreamGeometry();
        using(var c=bow.Open()){
            c.BeginFigure(new Point(-23,-41-10*lift),false,false);
            c.LineTo(new Point(-23,top),true,false);
            c.BezierTo(new Point(-23,top-23*k),new Point(mid-dx*k,top-23+dy*(1-k)),new Point(mid,top-23+dy),true,true);
            c.BezierTo(new Point(mid+dx*k,top-23+dy*(1+k)),new Point(end,top-23*k+2*dy),new Point(end,top+2*dy),true,true);
            c.LineTo(new Point(end,top+24+2*dy),true,true);
        }
        d.PushOpacity(1-P(510,83,Mech));d.DrawGeometry(null,Outline,bow);d.DrawGeometry(null,Metal,bow);d.Pop();
        d.PushTransform(new TranslateTransform(0,-43-12*fold));
        d.PushTransform(new TranslateTransform(-37,-h));
        d.DrawGeometry(Yellow,null,casing);
        d.Pop();
        d.PushOpacity(1-P(471,65,Mech));d.DrawGeometry(Paper,null,Hole);d.Pop();
        double logo=P(483,110,Mech);
        d.PushClip(new RectangleGeometry(new Rect(-37,-37,74*logo,74)));
        d.DrawGeometry(Paper,null,Emblem);d.Pop();
        d.Pop();d.Pop();
    }
    void Type(DrawingContext d){
        double enter=P(87,195,Snap),wipe=P(558,111,Mech);
        d.PushClip(new RectangleGeometry(new Rect(-212,-10,424,68)));
        d.PushOpacity(enter);Label(d,title,24+65*(1-enter)-72*wipe,360,46,-.13);d.Pop();d.Pop();
        double statusIn=P(303,145,Snap);
        d.PushOpacity(statusIn*(1-P(550,110,Mech)));
        d.PushTransform(new TranslateTransform(0,10*(1-statusIn)));
        Label(d,status,68,136,11);
        for(int side=-1;side<=1;side+=2)d.DrawLine(new Pen(White,1.4),new Point(side*82,68),new Point(side*108,68));
        d.Pop();d.Pop();
        double tip=206+56*(1-enter)+22*P(212,136,Mech)+140*wipe;
        d.PushOpacity(enter*(1-wipe));
        for(int side=-1;side<=1;side+=2){
            d.PushTransform(new MatrixTransform(side,0,0,1,tip*side,24));
            d.DrawLine(Thin,new Point(10,0),new Point(145,0));
            d.DrawGeometry(Yellow,null,Pointer);d.Pop();
        }
        d.Pop();
    }
    protected override void OnRender(DrawingContext d){
        double w=ActualWidth,h=ActualHeight;
        if(Time>=Duration||w<=0||h<=0)return;
        // Keep the opening seam from passing a skip click through to the timer.
        d.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,w,h));
        double opening=P(665,335,Mech),margin=(1-opening)*h/2;
        if(opening>0){
            var leaves=new GeometryGroup();
            leaves.Children.Add(new RectangleGeometry(new Rect(0,0,w,margin)));
            leaves.Children.Add(new RectangleGeometry(new Rect(0,h-margin,w,margin)));
            d.PushClip(leaves);
        }
        d.DrawRectangle(Paper,null,new Rect(0,0,w,h));
        double slit=P(38,218,Mech),power=P(0,190,Snap);
        d.PushClip(new RectangleGeometry(new Rect(0,h*.5*(1-slit),w,h*slit)));
        d.PushOpacity(.88+.12*P(125,150,Ease)-.15*P(294,50,Ease)+.15*P(344,70,Ease));
        double step=Math.Max(62,Math.Min(116,h*.092));
        d.PushOpacity(.86*power);
        for(double x=(w/2)%step;x<w;x+=step)d.DrawLine(GridPen,new Point(x,0),new Point(x,h));
        d.Pop();
        double scale=Math.Min(w/780,h/690);
        d.PushTransform(new MatrixTransform(scale,0,0,scale,w/2,h/2));
        Frame(d);Latch(d);Type(d);
        d.Pop();
        double sweep=P(115,415);
        d.PushOpacity(.34*Math.Sin(sweep*Math.PI));
        d.DrawRectangle(White,null,new Rect(0,(.08+.85*sweep)*h,w,1.4));d.Pop();
        d.PushOpacity(.47*(1-P(30,540)));
        d.DrawRectangle(raster,null,new Rect(0,0,w,h));
        d.Pop();d.Pop();d.Pop();
        double beam=w*(Time<500?power:P(598,114,Mech));
        d.PushOpacity(Time<500?1-P(102,95,Ease):P(534,90,Ease)*(1-P(677,56,Ease)));
        d.DrawRectangle(White,null,new Rect((w-beam)/2,h/2-1,beam,2));d.Pop();
        if(opening>0)d.Pop();
        double stripe=3*P(646,78,Ease)*(1-P(803,147,Ease));
        if(stripe>0){
            d.DrawRectangle(Yellow,null,new Rect(0,margin-stripe,w,stripe));
            d.DrawRectangle(Yellow,null,new Rect(0,h-margin,w,stripe));
        }
    }
 }
}
