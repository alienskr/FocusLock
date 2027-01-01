using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace FocusLock {
 // Same 630 x 600 coordinate space and ten planes as motion/fold.mjs.
 sealed class FoldMark : FrameworkElement {
    public static readonly Brush Paper=Palette.ColorOf("080A0A"), Ink=Palette.ColorOf("F6F6F4");
    static readonly Pen GridLine=new Pen(Palette.ColorOf("101212"),1);
    static readonly Pen ShackleEdge=new Pen(Paper,30), ShackleFill=new Pen(Palette.Signal,10);
    static readonly Pen GuidePen=new Pen(Palette.Signal,4), PointerPen=new Pen(Palette.ColorOf("858886"),1.6);
    static readonly Geometry Plane=Geometry.Parse("M-217 -125H217L0 250Z");
    static readonly Geometry Split=Geometry.Parse("M-370 -370H370V-9H-370Z M-370 82H370V370H-370Z");
    static readonly Geometry Guides=Geometry.Parse("M-212 -137h-25l12 21 M212 -137h25l-12 21 M-12 250l12 21 12-21");
    static readonly Geometry Tip=Geometry.Parse("M0 32l10 -5v10Z");
    static readonly Geometry Shackle=Geometry.Parse("M-23 -39V-68a23 23 0 0 1 46 0V-39");
    static readonly Geometry Body=Geometry.Parse("M-39 -55H39V-17L29 -7H-39Z");
    static readonly Geometry Keyhole=Geometry.Parse("M-3.8 -29a8 8 0 1 1 7.6 0V-19H-3.8Z");
    static readonly KeySpline Mech=new KeySpline(.7,0,.2,1), Ease=new KeySpline(.2,.7,.1,1), Snap=new KeySpline(.16,1,.3,1);
    static readonly DependencyProperty TimeProperty=DependencyProperty.Register("Time",typeof(double),typeof(FoldMark),
        new FrameworkPropertyMetadata(930.0,FrameworkPropertyMetadataOptions.AffectsRender));
    readonly Pen[] edges=new Pen[10];
    const double TitleSize=55, TitleGap=17, MaxNameWidth=255;
    // Match the 200/180 aspect ratio of the full-size return button.
    const double HanHeight=.95, HanWidth=HanHeight*200/180;
    readonly Geometry english,status;
    readonly DrawingBrush raster;
    Geometry appName;
    double titleWidth;
    public FoldMark(){
        IsHitTestVisible=false;
        for(int i=0;i<edges.Length;i++)edges[i]=new Pen(Palette.White,2+i*.17);
        english=FormatLine("A P P L I C A T I O N   L O C K E D",Surface.Wide,12,false).BuildGeometry(new Point());
        status=TitleShape("已锁定");
        raster=new DrawingBrush(new GeometryDrawing(Brushes.Black,null,new RectangleGeometry(new Rect(0,0,4,2)))){
            TileMode=TileMode.Tile,ViewboxUnits=BrushMappingMode.Absolute,ViewportUnits=BrushMappingMode.Absolute,
            Viewbox=new Rect(0,0,4,4),Viewport=new Rect(0,0,4,4)};
        raster.Freeze();
    }
    static FormattedText FormatLine(string text,FontFamily family,double size,bool bold){
        var face=new Typeface(family,FontStyles.Normal,bold?FontWeights.Bold:FontWeights.Normal,FontStretches.Normal);
        return new FormattedText(text,CultureInfo.CurrentUICulture,FlowDirection.LeftToRight,face,size,Ink,1);
    }
    static Geometry TitleShape(string text){
        // Shape mixed app names by run, so Latin glyphs keep their original proportions.
        var result=new GeometryGroup{FillRule=FillRule.Nonzero};
        double x=0;
        for(int i=0;i<text.Length;){
            int start=i;
            bool latin=text[i]<128;
            while(i<text.Length && (text[i]<128)==latin)i++;
            var line=FormatLine(text.Substring(start,i-start),latin?Surface.Heavy:Surface.Chinese,TitleSize,true);
            var shape=line.BuildGeometry(new Point());
            var b=shape.Bounds;
            double sx=latin?1:HanWidth,sy=latin?1:HanHeight;
            if(!b.IsEmpty){
                shape.Transform=new MatrixTransform(sx,0,0,sy,x,-(b.Y+b.Height/2)*sy);
                result.Children.Add(shape);
            }
            x+=line.WidthIncludingTrailingWhitespace*sx;
        }
        result.Freeze();
        return result;
    }
    public void SetTitle(string name){
        appName=FitName(String.IsNullOrWhiteSpace(name)?"应用":name.Trim());
        titleWidth=appName.Bounds.IsEmpty?status.Bounds.Width:appName.Bounds.Width+TitleGap+status.Bounds.Width;
        System.Windows.Automation.AutomationProperties.SetName(this,name+" 已锁定");
        InvalidateVisual();
    }
    static Geometry FitName(string name){
        // Keep whole graphemes and bound the number of layouts for long filenames.
        var best=TitleShape(name);
        if(best.Bounds.Width<=MaxNameWidth)return best;
        var chars=new StringInfo(name);
        int lo=1,hi=chars.LengthInTextElements-1;
        while(lo<=hi){
            int count=(lo+hi)/2;
            string text=chars.SubstringByTextElements(0,count).TrimEnd()+"…";
            var candidate=TitleShape(text);
            if(candidate.Bounds.Width<=MaxNameWidth || count==1){
                best=candidate;
                lo=count+1;
            }else hi=count-1;
        }
        return best;
    }
    public void Start(){
        var a=new DoubleAnimation(0,930,TimeSpan.FromMilliseconds(930)){FillBehavior=FillBehavior.Stop};
        BeginAnimation(TimeProperty,SystemParameters.ClientAreaAnimation?a:null);
    }
    static double Phase(double t,double start,double length,KeySpline curve=null){
        if(t<=start)return 0;
        if(t>=start+length)return 1;
        double u=(t-start)/length;
        return curve==null?u:curve.GetSplineProgress(u);
    }
    static void Label(DrawingContext dc,Geometry glyphs,double y,double maxWidth,double height){
        var b=glyphs.Bounds;
        if(b.IsEmpty||b.Width==0||b.Height==0)return;
        double sx=Math.Min(maxWidth/b.Width,1.22);
        double sy=Math.Min(height/b.Height,sx*1.23);
        dc.PushTransform(new MatrixTransform(sx,0,0,sy,-(b.X+b.Width/2)*sx,y-(b.Y+b.Height/2)*sy));
        dc.DrawGeometry(Ink,null,glyphs);
        dc.Pop();
    }
    void DrawPlanes(DrawingContext dc,double t){
        dc.PushClip(Split);
        dc.PushTransform(new TranslateTransform(0,-22));
        for(int i=0;i<edges.Length;i++){
            double u=Phase(t,114+31*i,280,Ease);
            if(u==0)continue;
            double s=(1-i*.066)*(1+(.20+i*.043)*(1-u));
            dc.PushOpacity((1-i*.086)*Math.Min(1,u/.4));
            dc.PushTransform(new RotateTransform((i-4)*1.9+6*(1-u)));
            dc.PushTransform(new ScaleTransform(s,s));
            dc.DrawGeometry(null,edges[i],Plane);
            dc.Pop();dc.Pop();dc.Pop();
        }
        double g=Phase(t,392,245,Mech);
        dc.PushOpacity(g);
        dc.PushTransform(new RotateTransform(-7.6));
        dc.PushTransform(new ScaleTransform(1.21-.21*g,1.21-.21*g));
        dc.DrawGeometry(null,GuidePen,Guides);
        dc.Pop();dc.Pop();dc.Pop();
        dc.Pop();dc.Pop(); // Shared -22 offset and lettering cutout.
        double p=Phase(t,494,235,Snap);
        dc.PushOpacity(p);
        dc.PushTransform(new ScaleTransform(1.34-.34*p,1));
        double tipX=Math.Max(178,titleWidth/2+22);
        for(int side=-1;side<=1;side+=2){
            dc.PushTransform(new ScaleTransform(side,1));
            dc.DrawLine(PointerPen,new Point(tipX+2,32),new Point(263,32));
            dc.PushTransform(new TranslateTransform(tipX,0));
            dc.DrawGeometry(Palette.Signal,null,Tip);
            dc.Pop();dc.Pop();
        }
        dc.Pop();dc.Pop();
    }
    void DrawLock(DrawingContext dc,double t){
        double impact=3*(Phase(t,644,75)-Phase(t,719,75));
        dc.PushOpacity(Phase(t,430,115));
        dc.PushTransform(new TranslateTransform(0,-5+impact));
        dc.DrawRectangle(Paper,null,new Rect(-49,-52,98,54));
        dc.PushTransform(new TranslateTransform(0,-22*(1-Phase(t,462,190,Mech))));
        dc.DrawGeometry(null,ShackleEdge,Shackle);
        dc.DrawGeometry(null,ShackleFill,Shackle);
        dc.Pop();
        dc.DrawGeometry(Palette.Signal,null,Body);
        dc.DrawGeometry(Paper,null,Keyhole);
        dc.Pop();dc.Pop();
        double u=Phase(t,565,270);
        dc.PushOpacity(.8*Phase(u,0,.26)-.4*Phase(u,.26,.2)+.6*Phase(u,.46,.26));
        dc.PushTransform(new TranslateTransform(-7+9*Phase(u,0,.26)-3*Phase(u,.26,.2)+Phase(u,.46,.26),0));
        // Reuse the exact same status outline and baseline on every application.
        var b=status.Bounds;
        double top=25-b.Y-b.Height/2;
        if(!appName.Bounds.IsEmpty){
            var a=appName.Bounds;
            dc.PushTransform(new TranslateTransform(-titleWidth/2-a.X,25-a.Y-a.Height/2));
            dc.DrawGeometry(Ink,null,appName);
            dc.Pop();
        }
        dc.PushTransform(new TranslateTransform(titleWidth/2-b.Right,top));
        dc.DrawGeometry(Ink,null,status);
        dc.Pop();
        Label(dc,english,68,233,10);
        dc.DrawRectangle(Ink,null,new Rect(-143,67,20,1.5));
        dc.DrawRectangle(Ink,null,new Rect(123,67,20,1.5));
        dc.Pop();dc.Pop();
    }
    protected override void OnRender(DrawingContext dc){
        if(appName==null)return;
        double w=ActualWidth,h=ActualHeight,t=(double)GetValue(TimeProperty);
        if(w<=0||h<=0)return;
        bool narrow=w<=640 && h>500;
        double center=narrow ? .435 : .4775;
        double scale=Math.Min(w/(narrow?573:630),h*(narrow ? .63 : .805)/600);
        // Only animate the graphics. The window behind them stays opaque from frame one.
        double reveal=Phase(t,85,270,Mech);
        dc.PushClip(new RectangleGeometry(new Rect(0,h*.48*(1-reveal),w,h*reveal)));
        double u=t/760;
        double power=.18+.77*Phase(u,0,.32)-.47*Phase(u,.32,.09)+.52*Phase(u,.41,.1)
            -.26*Phase(u,.67,.05)+.26*Phase(u,.72,.09);
        dc.PushOpacity(Math.Min(1,power));
        double pitch=Math.Min(116,Math.Max(64,h*.092));
        for(double x=w/2%pitch;x<w;x+=pitch)dc.DrawLine(GridLine,new Point(x,0),new Point(x,h));
        dc.PushTransform(new TranslateTransform(w/2,h*center));
        dc.PushTransform(new ScaleTransform(scale,scale));
        DrawPlanes(dc,t);
        DrawLock(dc,t);
        dc.Pop();dc.Pop();dc.Pop();dc.Pop();
        if(t<900){
            dc.PushOpacity(.68*(1-t/900));
            dc.DrawRectangle(raster,null,new Rect(0,0,w,h));
            dc.Pop();
        }
        if(t<245){
            double beam=w*Phase(t,0,245);
            dc.PushOpacity(Phase(t,0,80)*(1-Phase(t,155,90)));
            dc.DrawRectangle(Ink,null,new Rect((w-beam)/2,h*.48,beam,2));
            dc.Pop();
        }
        if(t>190&&t<705){
            double scan=Phase(t,190,515);
            dc.PushOpacity(.32*Math.Sin(Math.PI*scan));
            dc.DrawRectangle(Ink,null,new Rect(0,(.12+.75*scan)*h,w,2));
            dc.Pop();
        }
    }
 }
}
