using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

partial class RareCut {
 // Native WPF adaptation of d3motion-core.js. Sample the spring at 120 Hz.
 class SoftCurve : EasingFunctionBase {
  readonly KeySpline spline=new KeySpline(.22,1,.36,1);
  protected override Freezable CreateInstanceCore(){return new SoftCurve();}
  protected override double EaseInCore(double p){
   return spline.GetSplineProgress(p);
  }
  protected override bool FreezeCore(bool isChecking){
   return base.FreezeCore(isChecking) && Freeze(spline,isChecking);
  }
 }
 static readonly SoftCurve soft=CreateSoftCurve();
 static SoftCurve CreateSoftCurve(){
  var curve=new SoftCurve{EasingMode=EasingMode.EaseIn};
  curve.Freeze();
  return curve;
 }
 static DoubleAnimationUsingKeyFrames Spring(double value,double target,int stiffness,int damping){
  var motion=new DoubleAnimationUsingKeyFrames();
  double velocity=0;
  const double dt=1.0/120;
  for(int step=0;step<100;step++){
   motion.KeyFrames.Add(new LinearDoubleKeyFrame(value,TimeSpan.FromSeconds(step*dt)));
   velocity+=(-stiffness*(value-target)-damping*velocity)*dt;
   value+=velocity*dt;
   if(Math.Abs(value-target)<.0002 && Math.Abs(velocity)<.002)break;
  }
  motion.KeyFrames.Add(new LinearDoubleKeyFrame(target,TimeSpan.FromSeconds(motion.KeyFrames.Count*dt)));
  return motion;
 }
 static ScaleTransform ScaleFor(FrameworkElement element){
  var scale=element.RenderTransform as ScaleTransform;
  if(scale==null || scale.IsFrozen){
   scale=new ScaleTransform();
   element.RenderTransformOrigin=new System.Windows.Point(.5,.5);
   element.RenderTransform=scale;
  }
  return scale;
 }
 static void PressMotion(FrameworkElement element,double target,bool release){
  if(!SystemParameters.ClientAreaAnimation)return;
  var scale=ScaleFor(element);
  var motion=release ? Spring(scale.ScaleX,target,280,22) : Spring(scale.ScaleX,target,900,50);
  scale.BeginAnimation(ScaleTransform.ScaleXProperty,motion);
  scale.BeginAnimation(ScaleTransform.ScaleYProperty,motion);
 }
 // Hold the first frame during the stagger, then return to the normal WPF value.
 static DoubleAnimationUsingKeyFrames Ease(double from,double to,int ms,int delay=0){
  var animation=new DoubleAnimationUsingKeyFrames{FillBehavior=FillBehavior.Stop};
  animation.KeyFrames.Add(new DiscreteDoubleKeyFrame(from,TimeSpan.Zero));
  if(delay>0)animation.KeyFrames.Add(new DiscreteDoubleKeyFrame(from,TimeSpan.FromMilliseconds(delay)));
  animation.KeyFrames.Add(new EasingDoubleKeyFrame(to,TimeSpan.FromMilliseconds(ms+delay),soft));
  return animation;
 }
 static void Rise(FrameworkElement element,int delay,bool hero=false){
  if(!SystemParameters.ClientAreaAnimation)return;
  int duration=hero ? 900 : 450;
  var offset=new TranslateTransform();
  element.RenderTransform=offset;
  offset.BeginAnimation(TranslateTransform.YProperty,Ease(hero ? 24 : 6,0,duration,delay));
  element.BeginAnimation(UIElement.OpacityProperty,Ease(0,1,duration,delay));
  if(!hero)return;
  var blur=new System.Windows.Media.Effects.BlurEffect{Radius=0};
  element.Effect=blur;
  var focus=Ease(6,0,duration,delay);
  focus.Completed+=delegate{if(element.Effect==blur)element.Effect=null;};
  blur.BeginAnimation(System.Windows.Media.Effects.BlurEffect.RadiusProperty,focus);
 }
 void ShowHome(){
  var home=Find<Viewbox>("EmptyState");
  home.Visibility=Visibility.Visible;
  Rise(Find<TextBlock>("HomeTitle"),0,true);
  Rise(Find<TextBlock>("HomeHint"),160,true);
 }
 async Task LeavePage(){
  if(!SystemParameters.ClientAreaAnimation)return;
  if(clip!=null){
   var veil=Find<Border>("VideoVeil");
   double current=veil.Opacity;
   veil.Opacity=1;
   veil.BeginAnimation(UIElement.OpacityProperty,Ease(current,1,150));
   await Task.Delay(150);
   return;
  }
  var home=Find<Viewbox>("EmptyState");
  if(home.Visibility!=Visibility.Visible)return;
  var scale=ScaleFor(home);
  var blur=new System.Windows.Media.Effects.BlurEffect();
  home.Effect=blur;
  home.BeginAnimation(UIElement.OpacityProperty,Ease(1,0,400));
  blur.BeginAnimation(System.Windows.Media.Effects.BlurEffect.RadiusProperty,Ease(0,10,400));
  var shrink=Ease(1,.94,500);
  scale.BeginAnimation(ScaleTransform.ScaleXProperty,shrink);
  scale.BeginAnimation(ScaleTransform.ScaleYProperty,shrink);
  await Task.Delay(220);
  home.Visibility=Visibility.Collapsed;
  home.Effect=null;
  home.BeginAnimation(UIElement.OpacityProperty,null);
  home.RenderTransform=Transform.Identity;
 }
 void ShowEditor(bool first){
  if(!SystemParameters.ClientAreaAnimation)return;
  if(first)open.BeginAnimation(UIElement.OpacityProperty,Ease(0,1,350));
  int delay=0;
  foreach(FrameworkElement row in Find<StackPanel>("Editor").Children){
   if(row.Visibility==Visibility.Collapsed)continue;
   Rise(row,delay);
   delay+=first ? 80 : 30;
  }
  Rise(status,delay);
 }
 static void Reveal(FrameworkElement element,bool info=false){
  if(!SystemParameters.ClientAreaAnimation)return;
  var scale=new ScaleTransform();
  var offset=new TranslateTransform();
  var group=new TransformGroup();
  group.Children.Add(scale);
  group.Children.Add(offset);
  element.RenderTransformOrigin=new System.Windows.Point(.5,info ? 0 : .5);
  element.RenderTransform=group;
  var pop=new DoubleAnimationUsingKeyFrames{FillBehavior=FillBehavior.Stop};
  pop.KeyFrames.Add(new DiscreteDoubleKeyFrame(info ? .97 : .9,TimeSpan.Zero));
  pop.KeyFrames.Add(new SplineDoubleKeyFrame(1,TimeSpan.FromMilliseconds(220),new KeySpline(.2,1.5,.4,1)));
  scale.BeginAnimation(ScaleTransform.ScaleXProperty,pop);
  scale.BeginAnimation(ScaleTransform.ScaleYProperty,pop);
  if(info)offset.BeginAnimation(TranslateTransform.YProperty,Ease(-6,0,220));
  element.BeginAnimation(UIElement.OpacityProperty,Ease(0,1,220));
 }
 [System.Runtime.InteropServices.DllImport("user32.dll")]
 static extern int GetWindowLong(IntPtr window,int index);
 [System.Runtime.InteropServices.DllImport("user32.dll")]
 static extern int SetWindowLong(IntPtr window,int index,int value);

 void MakeFeedbackClickThrough(object sender,EventArgs args){
  const int extendedStyle=-20;
  const int transparent=0x20;
  const int noActivate=0x08000000;
  var source=PresentationSource.FromVisual(Find<Grid>("PlaybackBadge")) as System.Windows.Interop.HwndSource;
  if(source==null)return;
  int style=GetWindowLong(source.Handle,extendedStyle);
  SetWindowLong(source.Handle,extendedStyle,style|transparent|noActivate);
 }

 void SetupMotion(){
  Find<System.Windows.Controls.Primitives.Popup>("Feedback").Opened+=MakeFeedbackClickThrough;
  foreach(string id in new[]{"Explorer","Fps","CancelExport","Mute","Open","Replay","Save","Quality","Play"}){
   var button=Find<Button>(id);
   var background=((SolidColorBrush)button.Background).Clone();
   var foreground=((SolidColorBrush)button.Foreground).Clone();
   var normalBackground=background.Color;
   var normalForeground=foreground.Color;
   button.Background=background;
   button.Foreground=foreground;
   Action update=delegate{
    bool highlight=button.IsEnabled && button.IsMouseOver;
    TransitionColor(background,highlight ? Colors.White : normalBackground);
    TransitionColor(foreground,highlight ? Colors.Black : normalForeground);
   };
   button.MouseEnter+=delegate{update();};
   button.MouseLeave+=delegate{update();};
   button.IsEnabledChanged+=delegate{update();};
   button.PreviewMouseLeftButtonDown+=delegate{PressMotion(button,.97,false);};
   button.LostMouseCapture+=delegate{PressMotion(button,1,true);};
  }
  w.Loaded+=delegate{
   Rise(Find<StackPanel>("Brand"),0);
   Rise(Find<StackPanel>("Actions"),80);
   if(File.Exists(startupFile))Find<Viewbox>("EmptyState").Visibility=Visibility.Collapsed;
   else ShowHome();
  };
  w.LocationChanged+=delegate{HideFeedback();};
  w.SizeChanged+=delegate{HideFeedback();};
  w.Deactivated+=delegate{HideFeedback();};
  feedbackTimer.Tick+=delegate{HideFeedback();};
 }
 static void TransitionColor(SolidColorBrush brush,Color target){
  Color previous=brush.Color;
  brush.BeginAnimation(SolidColorBrush.ColorProperty,null);
  brush.Color=target;
  if(SystemParameters.ClientAreaAnimation && previous!=target)
   brush.BeginAnimation(SolidColorBrush.ColorProperty,new ColorAnimation(previous,target,TimeSpan.FromMilliseconds(200)){
    FillBehavior=FillBehavior.Stop
   });
 }

 readonly DispatcherTimer feedbackTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(640)};
 void HideFeedback(){
  feedbackTimer.Stop();
  Find<System.Windows.Controls.Primitives.Popup>("Feedback").IsOpen=false;
 }
 void ShowPlaybackBadge(){
  var popup=Find<System.Windows.Controls.Primitives.Popup>("Feedback");
  var badge=Find<Grid>("PlaybackBadge");
  bool animate=SystemParameters.ClientAreaAnimation;
  var incoming=Find<UIElement>(playing ? "PlayIcon" : "PauseIcon");
  var outgoing=Find<UIElement>(playing ? "PauseIcon" : "PlayIcon");
  double start=popup.IsOpen ? incoming.Opacity : 0;
  double previous=popup.IsOpen ? outgoing.Opacity : 0;
  popup.PlacementTarget=video;
  if(w.IsVisible)popup.IsOpen=true;
  var fade=new DoubleAnimationUsingKeyFrames{FillBehavior=FillBehavior.Stop};
  fade.KeyFrames.Add(new LinearDoubleKeyFrame(animate ? start : 1,TimeSpan.Zero));
  fade.KeyFrames.Add(new EasingDoubleKeyFrame(1,TimeSpan.FromMilliseconds(160),soft));
  fade.KeyFrames.Add(new LinearDoubleKeyFrame(1,TimeSpan.FromMilliseconds(245)));
  fade.KeyFrames.Add(new EasingDoubleKeyFrame(0,TimeSpan.FromMilliseconds(620),soft));
  incoming.BeginAnimation(UIElement.OpacityProperty,fade);
  outgoing.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(previous,0,TimeSpan.FromMilliseconds(animate ? 135 : 0)){
   EasingFunction=soft,FillBehavior=FillBehavior.Stop
  });
  var scale=ScaleFor(badge);
  var pop=Spring(animate ? .86 : 1,1,520,16);
  scale.BeginAnimation(ScaleTransform.ScaleXProperty,pop);
  scale.BeginAnimation(ScaleTransform.ScaleYProperty,pop);
  feedbackTimer.Stop();
  feedbackTimer.Start();
 }
}
