using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using Windows.Media.Editing;
using Windows.Media.MediaProperties;
using Windows.Media.Transcoding;
using Windows.Storage;

partial class RareCut {
 Button quality;
 int resolution;

 static VideoEncodingProperties VideoSettings(MediaClip clip,int target){
  var settings=MediaEncodingProfile.CreateMp4(VideoEncodingQuality.HD1080p).Video;
  ConfigureVideo(clip.GetVideoEncodingProperties(),settings,target);
  return settings;
 }

 static void ConfigureVideo(VideoEncodingProperties input, VideoEncodingProperties output, int target){
  double scale=target==0 ? 1 : Math.Min(1.0,(double)target/Math.Min(input.Width,input.Height));
  output.Width=(uint)Math.Max(2,2*Math.Round(input.Width*scale/2));
  output.Height=(uint)Math.Max(2,2*Math.Round(input.Height*scale/2));
  if(input.FrameRate.Denominator>0 && input.FrameRate.Numerator>0){
   output.FrameRate.Numerator=input.FrameRate.Numerator;
   output.FrameRate.Denominator=input.FrameRate.Denominator;
  }
  if(target==0){
   output.Bitrate=input.Bitrate>0 ? input.Bitrate : 16000000;
   return;
  }
  double fps=(double)output.FrameRate.Numerator/Math.Max(1u,output.FrameRate.Denominator);
  double rate=target>=2160 ? 45 : target>=1440 ? 24 : target>=1080 ? 10 : target>=720 ? 5 : 2.5;
  output.Bitrate=(uint)(rate*1000000*(fps>35 ? 1.5 : 1));
 }

 void SetQuality(int target){
  resolution=target;
  quality.Content="Quality · "+(target==0 ? "Source" : target+"p")+"  ⌄";
 }

 void ShowQualityMenu(){
  var input=clip.GetVideoEncodingProperties();
  var menu=OptionsMenu(quality,"Export quality");
  foreach(int target in new int[]{0,2160,1440,1080,720,480}){
   if(target>Math.Min(input.Width,input.Height))continue;
   var videoSettings=VideoSettings(clip,target);
   string label=target==0 ? "Source" : target+"p";
   var item=new MenuItem {
    Header=label, Tag=videoSettings.Width+" × "+videoSettings.Height,
    IsChecked=target==resolution
   };
   int choice=target;
   item.Click+=delegate{SetQuality(choice);};
   menu.Items.Add(item);
  }
  menu.IsOpen=true;
 }

 static ContextMenu OptionsMenu(Button target,string title){
  var menu=(ContextMenu)XamlReader.Parse(OptionsLayout.Replace("{title}",title));
  menu.PlacementTarget=target;
  menu.Opened+=delegate{Reveal((FrameworkElement)VisualTreeHelper.GetChild(menu,0));};
  return menu;
 }

 static async Task<string> Export(MediaClip clip,double start,double end,string output,int target,IProgress<double> progress,CancellationToken token) {
  var part=clip.Clone();
  part.TrimTimeFromStart=TimeSpan.FromSeconds(start);
  part.TrimTimeFromEnd=TimeSpan.FromTicks(Math.Max(0,clip.OriginalDuration.Ticks-TimeSpan.FromSeconds(end).Ticks));
  var edit=new MediaComposition(); edit.Clips.Add(part);
  var profile=MediaEncodingProfile.CreateMp4(VideoEncodingQuality.HD1080p);
  ConfigureVideo(clip.GetVideoEncodingProperties(),profile.Video,target);
  var temp=Path.Combine(Path.GetDirectoryName(output),".rarecut-"+Guid.NewGuid().ToString("N")+".mp4");
  try {
   using(File.Create(temp)){}
   var file=await StorageFile.GetFileFromPathAsync(temp).Resolve<StorageFile>();
   token.ThrowIfCancellationRequested();
   var render=edit.RenderToFileAsync(file,MediaTrimmingPreference.Precise,profile);
   var rendering=render.Resolve(progress);
   TranscodeFailureReason result;
   using(token.Register(render.Cancel)){
    try{result=await rendering;}
    catch(Exception){token.ThrowIfCancellationRequested();throw;}
   }
   token.ThrowIfCancellationRequested();
   if(result!=TranscodeFailureReason.None) throw new Exception(result.ToString());
   return PublishClip(temp,output);
  } finally {if(File.Exists(temp)) File.Delete(temp);}
 }

 static string ExportDestination(string videos,string source){
  if(String.IsNullOrWhiteSpace(videos))throw new DirectoryNotFoundException("Videos folder not found.");
  var folder=Directory.CreateDirectory(Path.Combine(videos,"trimmed"));
  var name=Path.GetFileNameWithoutExtension(source);
  if(name.Length>120)name=name.Substring(0,120).TrimEnd();
  return Path.Combine(folder.FullName,name+" - cut.mp4");
 }

 static string PublishClip(string temp,string destination){
  var folder=Path.GetDirectoryName(destination);
  var name=Path.GetFileNameWithoutExtension(destination);
  string candidate=destination;
  for(int number=2;;number++){
   try{
    File.Move(temp,candidate);
    return candidate;
   }catch(IOException){
    if(!File.Exists(candidate) && !Directory.Exists(candidate))throw;
    candidate=Path.Combine(folder,name+" ("+number+").mp4");
   }
  }
 }

 int fps;
 bool interpolate;
 CancellationTokenSource cancelExport;
 Button fpsButton;

 void SetRate(int value,bool ai){
  fps=value;
  interpolate=ai;
  fpsButton.Content=(ai ? "AI · " : "")+(value==0 ? "FPS · Source" : value+" FPS")+"  ⌄";
 }

 double SourceRate(){
  var rate=clip.GetVideoEncodingProperties().FrameRate;
  return rate.Denominator==0 ? 0 : (double)rate.Numerator/rate.Denominator;
 }

 void ShowRates(){
  var menu=OptionsMenu(fpsButton,"Frames per second");
  double source=SourceRate();
  foreach(int option in new[]{0,24,30,60,90,120,-60,-90}){
   int rate=Math.Abs(option);
   bool ai=option<0;
   if(ai && (source<1 || source>=rate-.15))continue;
   if(!ai && rate>source+.15 && source>0)continue;
   var item=new MenuItem{
    Header=rate==0 ? "Source" : rate+" FPS",
    Tag=ai ? "Local AI" : rate==0 ? source.ToString("0.##")+" FPS" : "Standard",
    IsChecked=fps==rate && interpolate==ai
   };
   item.Click+=delegate{SetRate(rate,ai);};
   menu.Items.Add(item);
  }
  menu.IsOpen=true;
 }

 async void Save(){
  if(busy || clip==null)return;
  Pause();
  busy=true;
  Refresh();
  int completed=0;
  var bar=Find<ProgressBar>("Progress");
  var progressRow=Find<DockPanel>("ProgressRow");
  progressRow.Visibility=Visibility.Visible;
  Find<Button>("CancelExport").Visibility=Visibility.Visible;
  bar.IsIndeterminate=true;
  bar.Value=0;
  status.Text=interpolate ? "Starting RIFE on this PC…" : "Preparing export…";
  var cancellation=new CancellationTokenSource();
  cancelExport=cancellation;
  LocalRenderer renderer=null;
  try{
   var videos=Environment.GetFolderPath(Environment.SpecialFolder.MyVideos,Environment.SpecialFolderOption.DoNotVerify);
   var output=ExportDestination(videos,path);
   var points=Boundaries();
   int count=points.Count-1;
   string saved=null;
   var settings=VideoSettings(clip,resolution);
   double source=SourceRate();
   if(fps!=0)renderer=await Task.Run(()=>new LocalRenderer(cancellation.Token));
   for(int i=0;i<count;i++){
    int part=i+1;
    double start=points[i],end=points[i+1];
    var progress=new Progress<double>(p=>{
     if(cancelExport!=cancellation || completed>=part)return;
     bar.IsIndeterminate=false;
     bar.Value=Math.Min(100,(100*(part-1)+p)/count);
     status.Text=(interpolate ? "Local AI · "+fps+" FPS · " : "Export · ")+part+" / "+count+"   ·   "+bar.Value.ToString("0")+" %";
    });
    if(renderer==null)saved=await Export(clip,start,end,output,resolution,progress,cancellation.Token);
    else{
     status.Text=(interpolate ? "Local AI interpolation" : "Conversion")+" · "+fps+" FPS · "+part+" / "+count;
     saved=await Task.Run(()=>renderer.Render(path,output,start,end,fps,interpolate,source,settings.Width,settings.Height,progress));
    }
    completed++;
   }
   status.Text=count==1 ? "Exported · "+saved : count+" clips exported · "+Path.GetDirectoryName(saved);
  }catch(Exception e){
   status.Text=(completed>0 ? completed+" clip(s) saved. " : "")+
    (e is OperationCanceledException ? "Export canceled." : "Export failed · "+e.Message);
  }finally{
   cancelExport=null;
   cancellation.Dispose();
   if(renderer!=null)renderer.Dispose();
   progressRow.Visibility=Visibility.Collapsed;
   busy=false;
   Refresh();
  }
 }
}
