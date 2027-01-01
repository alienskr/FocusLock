using System;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Xml.Linq;

namespace FocusLock {
 class Palette {
    public static SolidColorBrush ColorOf(string hex){
        var b=(SolidColorBrush)new BrushConverter().ConvertFromString("#"+hex);b.Freeze();return b;
    }
    public static readonly Brush Black=ColorOf("161616"),White=ColorOf("EDEDED"),Signal=ColorOf("FFFA00");
    public Brush Paper,Panel,Ink,Muted,Line,Chip,Red;
    public void ApplyScrollbars(ResourceDictionary resources){
        if(resources["RailHot"]==(Ink==White?Signal:Black))return;
        if(!resources.Contains("RailPanel")){
            using(var source=typeof(Palette).Assembly.GetManifestResourceStream("Scrollbars.xaml")){
                resources.MergedDictionaries.Add((ResourceDictionary)System.Windows.Markup.XamlReader.Load(source));
            }
        }
        bool dark=Ink==White;
        resources["RailPanel"]=Panel;
        resources["RailLine"]=Line;
        resources["RailThumb"]=Muted;
        resources["RailHot"]=dark?Signal:Black;
        resources["RailHotCuts"]=dark?Black:Signal;
        resources["RailOutline"]=dark?Signal:Black;
    }
    public Palette(bool dark){
        Paper=ColorOf(dark?"191919":"F4F4F2");Panel=ColorOf(dark?"222222":"FFFFFF");Ink=dark?White:Black;
        Muted=ColorOf(dark?"B5B5B5":"5C5C5C");Line=ColorOf(dark?"404040":"D9D9D6");
        Chip=ColorOf(dark?"343434":"E4E4E0");Red=ColorOf(dark?"FF8A7A":"B3261E");
    }
 }
 static class Art {
    static readonly Assembly Assembly=typeof(Art).Assembly;
    static readonly XElement[] Items=XElement.Load(Assembly.GetManifestResourceStream("art")).Elements().ToArray();
    static Geometry[] contours;
    static double N(XElement x,string key,double fallback=0){return (double?)x.Attribute(key)??fallback;}
    static DrawingGroup Read(XElement el,Brush ink,Brush paper,Brush inherited,Pen line){
        var group=new DrawingGroup{Opacity=N(el,"opacity",1)};
        string tx=(string)el.Attribute("transform");
        if(tx!=null){
            var nums=System.Text.RegularExpressions.Regex.Matches(tx,@"[-.\d]+").Cast<System.Text.RegularExpressions.Match>()
                .Select(num=>Double.Parse(num.Value,CultureInfo.InvariantCulture)).ToArray();
            group.Transform=new MatrixTransform(nums[2],0,0,nums[2],nums[0],nums[1]);
        }
        string v=(string)el.Attribute("fill");
        Brush fill=v=="none"?null:v=="currentColor"?ink:v==null?inherited:paper;
        if(el.Attribute("stroke")!=null||el.Attribute("stroke-width")!=null)line=new Pen(el.Attribute("stroke")!=null&&((string)el.Attribute("stroke")).Contains("var")?paper:ink,N(el,"stroke-width",1));
        Geometry g=null;
        switch(el.Name.LocalName){
            case "path":g=Geometry.Parse((string)el.Attribute("d"));break;
            case "circle":g=new EllipseGeometry(new Point(N(el,"cx"),N(el,"cy")),N(el,"r"),N(el,"r"));break;
            case "rect":g=new RectangleGeometry(new Rect(N(el,"x"),N(el,"y"),N(el,"width"),N(el,"height")),N(el,"rx"),N(el,"rx"));break;
        }
        if(g!=null)group.Children.Add(new GeometryDrawing(fill,line,g));
        foreach(var e in el.Elements())group.Children.Add(Read(e,ink,paper,fill,line));
        return group;
    }
    public static ImageSource Source(string name,Brush ink,Brush paper){
        int i;
        XElement item=name=="land"?Items[0]:Int32.TryParse(name,out i)&&i>=0&&i<5?Items[i+1]:
            Items.FirstOrDefault(e=>(string)e.Attribute("id")==name)??Items.First(e=>(string)e.Attribute("id")=="app");
        DrawingGroup g=Read(item,ink,paper,ink,null);
        g.Freeze();return new DrawingImage(g);
    }
    public static ImageSource Contours(Brush ink){
        if(contours==null){
            // Nested elevation lines around an asymmetric ridge. Build once per process.
            contours=new Geometry[28];
            for(int i=0;i<contours.Length;i++){
                var loop=new StreamGeometry();
                using(var ctx=loop.Open()){
                    for(int j=0;j<240;j++){
                        double a=2*Math.PI*j/240;
                        double r=24+12*i+7*Math.Sin(i*.45+2*a);
                        double x=r*(Math.Cos(a)+.12*Math.Sin(3*a))+.35*r*Math.Sin(a);
                        double y=.78*r*Math.Sin(a)+.11*r*Math.Cos(4*a+.06*i);
                        var point=new Point(x+13*Math.Sin(y/41),y+9*Math.Sin(x/36));
                        if(j==0)ctx.BeginFigure(point,false,true);
                        else ctx.LineTo(point,true,true);
                    }
                }
                loop.Freeze();
                contours[i]=loop;
            }
        }
        var group=new DrawingGroup();
        var pen=new Pen(ink,1.1);
        foreach(var g in contours)group.Children.Add(new GeometryDrawing(null,pen,g));
        group.Freeze();return new DrawingImage(group);
    }
 }
 class Surface : Canvas {
    public readonly Palette P;
    public static readonly FontFamily Chinese=new FontFamily("Microsoft YaHei UI");
    public static readonly FontFamily Heavy=new FontFamily(new Uri("pack://application:,,,/"),"./assets/#FocusDisplay800, Microsoft YaHei UI");
    public static readonly FontFamily Wide=new FontFamily(new Uri("pack://application:,,,/"),"./assets/#FocusDisplay600, Microsoft YaHei UI");
    public Surface(Palette p,double width,double height,Brush back=null){P=p;Width=width;Height=height;Background=back;}
    public T Put<T>(T obj,double x,double y) where T:FrameworkElement {
        Canvas.SetLeft(obj,x);Canvas.SetTop(obj,y);Children.Add(obj);return obj;
    }
    public Surface Sub(double x,double y,double w,double h,Brush bg=null){return Put(new Surface(P,w,h,bg),x,y);}
    public Rectangle Box(double x,double y,double w,double h,Brush color){return Put(new Rectangle{Width=w,Height=h,Fill=color},x,y);}
    public TextBlock T(string text,double x,double y,double width,double size,Brush color=null,bool bold=false,bool center=false,bool latin=false){
        var b=new TextBlock{Text=text,Width=width,FontFamily=latin?(bold?Heavy:Wide):Chinese,FontSize=size,
            FontWeight=bold&&!latin?FontWeights.Bold:FontWeights.Normal,Foreground=color??P.Ink,
            TextTrimming=TextTrimming.CharacterEllipsis,TextAlignment=center?TextAlignment.Center:TextAlignment.Left};
        return Put(b,x,y);
    }
    public void Title(string en,string zh,double x=21,double y=18){
        T("// "+en,x,y,Width-x,11,P.Muted,false,false,true);
        T(zh,x,y+17,Width-x,20,null,true);
    }
    public Image Icon(string name,double x,double y,double w,double h,Brush color=null){
        return Put(new Image{Width=w,Height=h,Source=Art.Source(name,color??P.Ink,P.Panel),Stretch=name=="land"?Stretch.Fill:Stretch.Uniform},x,y);
    }
    public void Stripe(double x,double y,double width,double h,Brush ink){
        var g=new GeometryGroup();
        for(double a=-h;a<width;a+=9)g.Children.Add(new LineGeometry(new Point(a,h),new Point(a+h,0)));
        Put(new Path{Data=g,Stroke=ink,StrokeThickness=1.45,Opacity=.24,Clip=new RectangleGeometry(new Rect(0,0,width,h))},x,y);
    }
    public static Geometry Cut(double w,double h,int edge,double c){
        Point[] pts;
        if(edge==1)pts=new[]{new Point(0,0),new Point(w-c,0),new Point(w,c),new Point(w,h),new Point(0,h)};
        else if(edge==2)pts=new[]{new Point(0,0),new Point(w,0),new Point(w,h),new Point(c,h),new Point(0,h-c)};
        else pts=new[]{new Point(0,0),new Point(w,0),new Point(w,h-c),new Point(w-c,h),new Point(0,h)};
        var shape=new StreamGeometry();
        using(var ctx=shape.Open()){ctx.BeginFigure(pts[0],true,true);ctx.PolyLineTo(pts.Skip(1).ToArray(),true,false);}
        shape.Freeze();return shape;
    }
    public static void Animate(Animatable target,DependencyProperty prop,double from,double to,int milliseconds,int delay=0){
        if(!SystemParameters.ClientAreaAnimation){target.SetValue(prop,to);return;}
        var frames=new DoubleAnimationUsingKeyFrames();
        frames.KeyFrames.Add(new DiscreteDoubleKeyFrame(from,KeyTime.FromTimeSpan(TimeSpan.Zero)));
        if(delay>0)frames.KeyFrames.Add(new DiscreteDoubleKeyFrame(from,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(delay))));
        frames.KeyFrames.Add(new SplineDoubleKeyFrame(to,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(milliseconds+delay)),new KeySpline(.7,0,.2,1)));
        target.BeginAnimation(prop,frames);
    }
    public Surface Panel(double x,double y,double w,double h,int corner=0,bool right=false){
        var a=Sub(x,y,w,h,P.Panel);
        if(corner>=0)a.Clip=Cut(w,h,corner,34);
        var strip=a.Box(0,0,w,5,P.Ink);var scale=new ScaleTransform(.14,1);
        strip.RenderTransformOrigin=new Point(right?1:0,0);strip.RenderTransform=scale;
        a.MouseEnter+=delegate{Animate(scale,ScaleTransform.ScaleXProperty,scale.ScaleX,1,370);};
        a.MouseLeave+=delegate{Animate(scale,ScaleTransform.ScaleXProperty,scale.ScaleX,.14,260);};
        return a;
    }
    static readonly ControlTemplate Template=new ControlTemplate(typeof(Button)){VisualTree=new FrameworkElementFactory(typeof(ContentPresenter))};
    public Button Hot(Surface face,double x,double y,string label,Action click){
        var b=new Button{Width=face.Width,Height=face.Height,Template=Template,Content=face,Cursor=Cursors.Hand,Padding=new Thickness(0)};
        AutomationProperties.SetName(b,label);
        b.Click+=delegate{click();};
        return Put(b,x,y);
    }
    public Button Btn(string label,double x,double y,double w,double h,Action click,Brush bg=null,Brush fg=null,double size=14,bool cut=true){
        var a=new Surface(P,w,h,bg??P.Chip);
        if(cut)a.Clip=Cut(w,h,0,Math.Min(10,h*.23));
        var fill=a.Box(0,0,w,h,Palette.Signal);
        var scale=new ScaleTransform(0,1);fill.RenderTransform=scale;
        var text=a.T(label,0,(h-size*1.38)/2,w,size,fg,true,true);
        var b=Hot(a,x,y,label,click);
        Action<bool> glow=on=>{
            Animate(scale,ScaleTransform.ScaleXProperty,scale.ScaleX,on?1:0,on?230:155);
            text.Foreground=on?Palette.Black:fg??P.Ink;
        };
        b.MouseEnter+=delegate{glow(true);};b.MouseLeave+=delegate{glow(false);};
        b.IsEnabledChanged+=delegate{b.Opacity=b.IsEnabled?1:.45;};
        return b;
    }
    public static void Reveal(FrameworkElement element,double width,double height,int duration=320){
        if(!SystemParameters.ClientAreaAnimation)return;
        var clip=new RectangleGeometry(new Rect(0,0,width,height));
        var scale=new ScaleTransform(0,1);
        clip.Transform=scale;element.Clip=clip;
        Animate(scale,ScaleTransform.ScaleXProperty,0,1,duration);
    }
 }
}
