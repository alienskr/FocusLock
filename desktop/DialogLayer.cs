using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace FocusLock {
 // Each layer owns its animation. Closing a previous panel cannot remove its successor.
 sealed class DialogLayer : Grid {
    internal readonly Surface Card;
    readonly bool sheet;
    readonly TranslateTransform slide=new TranslateTransform();
    readonly ScaleTransform shutter=new ScaleTransform();
    static readonly DependencyProperty ProgressProperty=DependencyProperty.Register(
        "Progress",typeof(double),typeof(DialogLayer),new PropertyMetadata(1.0,Changed));
    static void Changed(DependencyObject target,DependencyPropertyChangedEventArgs change){
        ((DialogLayer)target).Paint((double)change.NewValue);
    }
    void Paint(double fraction){
        Opacity=fraction;
        slide.Y=(1-fraction)*(sheet?Card.Height:12);
        shutter.ScaleY=fraction;
    }
    internal DialogLayer(Palette p,double width,double height,bool bottom){
        sheet=bottom;Focusable=true;ClipToBounds=true;
        Background=Palette.ColorOf("99161616");
        Card=new Surface(p,width,height,p.Panel){RenderTransform=slide};
        if(sheet)Card.Clip=Geometry.Parse("M30,0 H560 V510 H0 V30 Z");
        else{
            shutter.CenterY=height/2;
            var mask=new RectangleGeometry(new Rect(0,0,width,height)){Transform=shutter};
            Card.Clip=new CombinedGeometry(GeometryCombineMode.Intersect,Surface.Cut(width,height,0,27),mask);
        }
        Children.Add(new Viewbox{
            StretchDirection=StretchDirection.DownOnly,HorizontalAlignment=HorizontalAlignment.Center,
            VerticalAlignment=sheet?VerticalAlignment.Bottom:VerticalAlignment.Center,Child=Card
        });
    }
    internal void Transition(bool opening,Action done=null,bool switching=false){
        double from=opening?0:(double)GetValue(ProgressProperty);
        double to=opening?1:0;
        if(!SystemParameters.ClientAreaAnimation||from==to){
            BeginAnimation(ProgressProperty,null);
            SetValue(ProgressProperty,to);
            if(done!=null)done();
            return;
        }
        if(opening)SetValue(ProgressProperty,0.0);
        int ms=sheet?(opening?350:225):(opening?(switching?230:270):180);
        var frames=new DoubleAnimationUsingKeyFrames();
        if(switching)frames.BeginTime=TimeSpan.FromMilliseconds(130);
        var ease=opening?new KeySpline(.16,.92,.3,1):new KeySpline(.7,0,.3,1);
        frames.KeyFrames.Add(new DiscreteDoubleKeyFrame(from,KeyTime.FromTimeSpan(TimeSpan.Zero)));
        frames.KeyFrames.Add(new SplineDoubleKeyFrame(to,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(ms)),ease));
        if(done!=null)frames.Completed+=delegate{done();};
        BeginAnimation(ProgressProperty,frames);
    }
 }
}
