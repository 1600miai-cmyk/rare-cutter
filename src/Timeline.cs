using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

partial class RareCut {
 Canvas rail;
 Border startGrip,endGrip,selection,cursor;
 enum Drag { None, Start, End, Position }
 Drag drag;
 double offset,position;
 double Width { get { return Math.Max(1,rail.ActualWidth-40); } }
 double Pixel(double seconds){return 20+(total>0 ? Width*seconds/total : 0);}
 DispatcherTimer preview=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(40)};
 void SetupTimeline(){
  rail=Find<Canvas>("Rail");
  startGrip=Find<Border>("StartGrip");
  endGrip=Find<Border>("EndGrip");
  selection=Find<Border>("Selection");
  cursor=Find<Border>("Cursor");
  waveform=Find<System.Windows.Shapes.Path>("Waveform");
  cutLines=Find<System.Windows.Shapes.Path>("Cuts");
  rail.SizeChanged+=delegate{Draw();DrawWaveform();DrawCuts();};
  rail.MouseLeftButtonDown+=(s,e)=>{
   if(clip==null||busy)return;
   Pause();
   double x=e.GetPosition(rail).X;
   drag=startGrip.IsMouseOver ? Drag.Start : endGrip.IsMouseOver ? Drag.End : Drag.Position;
   offset=drag==Drag.Start ? x-Pixel(left) : drag==Drag.End ? x-Pixel(right) : 0;
   HideFeedback();
   if(drag==Drag.Start || drag==Drag.End)PressMotion(drag==Drag.Start ? startGrip : endGrip,1.12,false);
   rail.CaptureMouse();
   MoveTo(x);
   e.Handled=true;
  };
  rail.MouseMove+=(s,e)=>{if(drag!=Drag.None)MoveTo(e.GetPosition(rail).X);};
  rail.MouseLeftButtonUp+=(s,e)=>{
   if(drag==Drag.None)return;
   MoveTo(e.GetPosition(rail).X);
   rail.ReleaseMouseCapture();
  };
  rail.LostMouseCapture+=delegate{FinishTimelineDrag();};
  preview.Tick+=delegate{ShowFrame();};
 }
 double ClampToSelection(double seconds){return Math.Max(left,Math.Min(right,seconds));}
 void FinishTimelineDrag(){
  if(drag==Drag.None)return;
  if(drag==Drag.Start || drag==Drag.End)PressMotion(drag==Drag.Start ? startGrip : endGrip,1,true);
  position=ClampToSelection(position);
  drag=Drag.None;
  ShowFrame();
 }
 void MoveTo(double x){
  double seconds=Math.Max(0,Math.Min(total,(x-offset-20)*total/Width));
  double minimum=Math.Min(.01,total);
  if(drag==Drag.Start)left=Math.Max(0,Math.Min(seconds,right-minimum));
  if(drag==Drag.End)right=Math.Min(total,Math.Max(seconds,left+minimum));
  if(drag==Drag.Position)position=ClampToSelection(seconds);
  else DrawCuts();
  Draw();
  if(!preview.IsEnabled)preview.Start();
 }
 double PreviewPosition {
  get { return drag==Drag.Start ? left : drag==Drag.End ? right : position; }
 }
 void ShowFrame(){
  preview.Stop();
  video.Position=TimeSpan.FromSeconds(Math.Min(PreviewPosition,Math.Max(0,total-.001)));
 }
 void Draw(){
  Canvas.SetLeft(startGrip,Pixel(left)-20);
  Canvas.SetLeft(endGrip,Pixel(right));
  Canvas.SetLeft(selection,Pixel(left));
  selection.Width=Math.Max(0,Pixel(right)-Pixel(left));
  double visiblePosition=ClampToSelection(position);
  Canvas.SetLeft(cursor,Pixel(visiblePosition)-1);
  time.Text=Clock(visiblePosition);
  marks.Text="Start   "+Clock(left)+"          End   "+Clock(right)+"          Duration   "+Clock(right-left);
 }

 void Mark(bool first){
  if(drag!=Drag.None)return;
  Pause();
  if(first ? position>=right : position<=left)return;
  if(first)left=position;
  else right=position;
  DrawCuts();
  Draw();
 }

 readonly List<double> cuts=new List<double>();
 CancellationTokenSource analysis;
 double[] peaks;
 System.Windows.Shapes.Path waveform,cutLines;
 const string Hint="C to split at the playhead   ·   Ctrl+Z to undo a split";

 async void Analyze(string file,double duration){
  if(analysis!=null)analysis.Cancel();
  var current=new CancellationTokenSource();
  analysis=current;
  peaks=null;
  waveform.Data=null;
  try{
   var values=await Task.Run(()=>Waveform.Read(file,duration,current.Token));
   if(current.IsCancellationRequested)return;
   peaks=values;
   DrawWaveform();
  }catch(OperationCanceledException){
  }catch(Exception){
   if(!current.IsCancellationRequested)waveform.ToolTip="Waveform unavailable";
  }finally{
   if(analysis==current)analysis=null;
   current.Dispose();
  }
 }

 void DrawWaveform(){
  if(peaks==null)return;
  var bars=new StreamGeometry();
  int columns=Math.Max(1,(int)(Width/3));
  using(var pen=bars.Open()){
   for(int i=0;i<columns;i++){
    double peak=0;
    int start=i*peaks.Length/columns;
    int end=Math.Max(start+1,(i+1)*peaks.Length/columns);
    for(int j=start;j<end;j++)peak=Math.Max(peak,peaks[j]);
    if(peak<.002)continue;
    double height=8*Math.Sqrt(peak);
    double x=20+(i+.5)*Width/columns;
    pen.BeginFigure(new System.Windows.Point(x,24-height),false,false);
    pen.LineTo(new System.Windows.Point(x,24+height),true,false);
   }
  }
  bars.Freeze();
  waveform.Data=bars;
 }

 List<double> Boundaries(){
  var points=new List<double>{left};
  foreach(double cut in cuts)if(cut>left && cut<right)points.Add(cut);
  points.Sort();
  points.Add(right);
  return points;
 }
 void DrawCuts(){
  var lines=new StreamGeometry();
  var points=Boundaries();
  using(var pen=lines.Open()){
   for(int i=1;i<points.Count-1;i++){
    double x=Pixel(points[i]);
    pen.BeginFigure(new System.Windows.Point(x,9),false,false);
    pen.LineTo(new System.Windows.Point(x,39),true,false);
   }
  }
  lines.Freeze();
  cutLines.Data=lines;
  save.Content=points.Count==2 ? "Export MP4" : "Export "+(points.Count-1)+" clips";
 }
 void Cut(bool undo){
  if(drag!=Drag.None)return;
  if(undo){
   // The last cut that can be seen: one hidden outside the selection would vanish unnoticed.
   int last=cuts.FindLastIndex(p=>p>left && p<right);
   if(last<0)return;
   cuts.RemoveAt(last);
  }else{
   if(playing){
    position=ClampToSelection(video.Position.TotalSeconds);
    Pause();
   }
   if(position<=left || position>=right || Boundaries().Exists(p=>Math.Abs(p-position)<.04)){
    status.Text="Place the playhead inside the selection, at least 0.04 s from any cut.";
    return;
   }
   cuts.Add(position);
  }
  status.Text=Hint;
  DrawCuts();
  Draw();
 }
}
