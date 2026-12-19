using System.Collections.Generic;
using System.Runtime.InteropServices;
using System;
using System.IO;
using Windows.Foundation;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Markup;
using System.Windows.Shell;

using System.Windows.Threading;
using Microsoft.Win32;
using Windows.Storage;
using Windows.Media.Ocr;
using Windows.Media.Editing;
using Windows.Media.MediaProperties;
using Windows.Media.Transcoding;
using System.Threading.Tasks;
using System.Threading;

[assembly: System.Reflection.AssemblyVersion("21.19.0.0")]
[assembly: System.Reflection.AssemblyTitle("Rare Cutter")]
[assembly: System.Reflection.AssemblyProduct("Rare Cutter")]

static class AsyncBridge {
 public static Task<T> Resolve<T>(this IAsyncOperation<T> operation) {
  var t=new TaskCompletionSource<T>(); operation.Completed=(op,status)=>{try{t.TrySetResult(op.GetResults());}catch(Exception e){t.TrySetException(e);}}; return t.Task;
 }
 public static Task<T> Resolve<T>(this IAsyncOperationWithProgress<T,double> operation,IProgress<double> progress) {
  var t=new TaskCompletionSource<T>(); if(progress!=null) operation.Progress=(op,value)=>progress.Report(value);
  operation.Completed=(op,status)=>{try{t.TrySetResult(op.GetResults());}catch(Exception e){t.TrySetException(e);}}; return t.Task;
 }
}
class RareCut {
 [STAThread] public static void Main(string[] args) {
  if(args.Length==1 && (args[0]=="--refresh-integration" || args[0]=="--remove-integration")){
   try{
    string registered=Registry.GetValue(@"HKEY_CURRENT_USER\"+ExplorerSettings,"Executable",null) as string;
    if(args[0]=="--refresh-integration"){
     if(registered!=null && HasExplorerMenu())InstallExplorerAction();
    }else if(String.Equals(registered,AppPath,StringComparison.OrdinalIgnoreCase)){
     RemoveExplorerAction();
    }
   }catch(Exception e){Console.Error.WriteLine(e.Message);Environment.ExitCode=1;}
   return;
  }
  if(args.Length==1 && args[0]=="--test") { try { var testUi=new RareCut(); testUi.Init(); testUi.TestTimeline(); SynchronizationContext.SetSynchronizationContext(null); Test().GetAwaiter().GetResult(); } catch(Exception e){File.WriteAllText("work/test-error.txt",e.ToString()); Environment.ExitCode=1;} return; }
  var app=new Application();
  var ui=new RareCut();
  ui.Init();
  if(args.Length==1){
   ui.w.ContentRendered+=ui.LoadArgument;
   ui.startupFile=args[0];
  }
  if(args.Length==2 && args[0]=="--updated")
   ui.w.Loaded+=async delegate{await CleanupUpdate(args[1]);};
  app.Run(ui.w);
 }
 static async Task CleanupUpdate(string installer){
  try{
   var dir=Directory.GetParent(Path.GetFullPath(installer));
   if(dir==null || dir.Parent==null ||
      !String.Equals(dir.Parent.FullName.TrimEnd('\\'),Path.GetTempPath().TrimEnd('\\'),StringComparison.OrdinalIgnoreCase) ||
      !System.Text.RegularExpressions.Regex.IsMatch(dir.Name,@"\ARareCut-[0-9a-f]{32}\z") ||
      Path.GetFileName(installer)!="RareCut-Setup-v"+AppVersion.ToString(2)+".exe")return;
   for(int attempt=0;attempt<20;attempt++){
    await Task.Delay(500);
    try{File.Delete(installer);Directory.Delete(dir.FullName);return;}
    catch(IOException){}
    catch(UnauthorizedAccessException){}
   }
  }catch(ArgumentException){}
   catch(IOException){}
   catch(NotSupportedException){}
 }
 string startupFile;
 void LoadArgument(object sender,EventArgs e){
  w.ContentRendered-=LoadArgument;
  if(File.Exists(startupFile))Load(Path.GetFullPath(startupFile));
  else{
   if(Find<Viewbox>("EmptyState").Visibility!=Visibility.Visible)ShowHome();
   status.Text="Video not found · "+startupFile;
  }
 }

 Button quality;
 int resolution;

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
  var menu=(ContextMenu)XamlReader.Parse(QualityLayout);
  menu.PlacementTarget=quality;
  foreach(int target in new int[]{0,2160,1440,1080,720,480}){
   if(target>Math.Min(input.Width,input.Height))continue;
   var videoSettings=MediaEncodingProfile.CreateMp4(VideoEncodingQuality.HD1080p).Video;
   ConfigureVideo(input,videoSettings,target);
   string label=target==0 ? "Source" : target+"p";
   var item=new MenuItem {
    Header=label, Tag=videoSettings.Width+" × "+videoSettings.Height,
    IsChecked=target==resolution
   };
   int choice=target;
   item.Click+=delegate{SetQuality(choice);};
   menu.Items.Add(item);
  }
  menu.Opened+=delegate{Reveal((FrameworkElement)VisualTreeHelper.GetChild(menu,0));};
  menu.IsOpen=true;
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
 static async Task AddTestAudio(MediaComposition media){
  var wav=Path.GetFullPath("work/levels.wav");
  const int rate=44100;
  int bytes=rate*3*2;
  using(var writer=new BinaryWriter(File.Create(wav))){
   writer.Write("RIFF".ToCharArray());writer.Write(36+bytes);
   writer.Write("WAVEfmt ".ToCharArray());writer.Write(16);
   writer.Write((short)1);writer.Write((short)1);
   writer.Write(rate);writer.Write(rate*2);writer.Write((short)2);writer.Write((short)16);
   writer.Write("data".ToCharArray());writer.Write(bytes);
   for(int i=0;i<rate*3;i++){
    double amplitude=i<rate ? 0 : i<rate*2 ? 2000 : 26000;
    writer.Write((short)(amplitude*Math.Sin(2*Math.PI*440*i/rate)));
   }
  }
  var storage=await StorageFile.GetFileFromPathAsync(wav).Resolve<StorageFile>();
  var track=await BackgroundAudioTrack.CreateFromFileAsync(storage).Resolve<BackgroundAudioTrack>();
  media.BackgroundAudioTracks.Add(track);
 }
 static void TestEngine(){
  using(var renderer=new LocalRenderer(CancellationToken.None))renderer.CheckFiles();
 }
 static void TestClassicMenu(){
  if(!UsesClassicMenu || HasClassicMenu())return;   // never touch a menu that is in use
  try{
   InstallClassicMenu(AppPath);
   if(!HasClassicMenu())throw new Exception("The Windows 10 menu is missing.");
  }finally{RemoveClassicMenu();}
  if(HasClassicMenu())throw new Exception("The Windows 10 menu was not removed.");
 }
 static async Task Test(){
  TestEngine();
  TestClassicMenu();
  var c=MediaClip.CreateFromColor(Windows.UI.Colors.Gray,TimeSpan.FromSeconds(3)); var path=Path.GetFullPath("work/test-export.mp4");
  var fixture=Path.GetFullPath("work/test-source.mp4"); using(File.Create(fixture)){} var media=new MediaComposition(); media.Clips.Add(c);
  await AddTestAudio(media);
  var result=await media.RenderToFileAsync(await StorageFile.GetFileFromPathAsync(fixture).Resolve<StorageFile>(),MediaTrimmingPreference.Precise,MediaEncodingProfile.CreateMp4(VideoEncodingQuality.HD720p)).Resolve(null);
  if(result!=TranscodeFailureReason.None)throw new Exception(result.ToString());
  var loaded=await MediaClip.CreateFromFileAsync(await StorageFile.GetFileFromPathAsync(fixture).Resolve<StorageFile>()).Resolve<MediaClip>();
  var bins=Waveform.Read(fixture,3,CancellationToken.None);
  if(bins[600]>.01 || bins[2000]<.01 || bins[2000]>.25 || bins[3500]<.45)throw new Exception("Audio levels: "+bins[600]+", "+bins[2000]+", "+bins[3500]);
  var videos=Path.GetFullPath("work/Videos-"+Guid.NewGuid());
  var destination=ExportDestination(videos,fixture);
  foreach(int target in new int[]{0,720,480}){

  path=await Export(loaded,0.5,2,destination,target,null,CancellationToken.None);
  if(target==480 && !path.EndsWith(" (3).mp4"))throw new Exception(path);
  var read=await MediaClip.CreateFromFileAsync(await StorageFile.GetFileFromPathAsync(path).Resolve<StorageFile>()).Resolve<MediaClip>();
  var actual=read.GetVideoEncodingProperties();
  if(actual.Height!=(target==480 ? 480 : 720) || actual.Width!=(target==480 ? 854 : 1280))throw new Exception(actual.Width+"x"+actual.Height);
  if(Math.Abs(read.OriginalDuration.TotalSeconds-1.5)>.11) throw new Exception("Exported duration "+read.OriginalDuration);
  }
 }
 Window w; MediaElement video; Button play,open,save; TextBlock name,status,time,marks;
 MediaClip clip; string path; double left,right,total; bool playing,busy;
 static string Clock(double n){return TimeSpan.FromSeconds(Math.Max(0,n)).ToString(n>=3600?@"h\:mm\:ss\.ff":@"mm\:ss\.ff");}
 T Find<T>(string id) where T:class{return (T)w.FindName(id);}
 static OpenFileDialog ClipPicker(){
  return new OpenFileDialog {
   Title="Open clip",
   InitialDirectory=Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),
   Filter="Video clips|*.mp4;*.mkv;*.mov;*.m4v|All files|*.*",
   RestoreDirectory=true
  };
 }

 void ChooseClip(){
  if(busy || drag!=Drag.None)return;
  if(playing)Pause();
  var dialog=ClipPicker();
  if(dialog.ShowDialog(w)==true)Load(dialog.FileName);
 }

 [System.Runtime.InteropServices.DllImport("user32.dll")]
 static extern void mouse_event(uint flags,uint x,uint y,uint data,UIntPtr extra);

 // The NVIDIA overlay can be rendered without a Windows accessibility tree.
 // Read just the sidebar in memory while the user opens the capture settings.
 static async Task<OcrResult> ReadPanel(OcrEngine engine,System.Drawing.Rectangle screen){
  int width=Math.Min(580,screen.Width);
  int height=Math.Min(1000,screen.Height);
  using(var image=new System.Drawing.Bitmap(width,height))
  using(var graphics=System.Drawing.Graphics.FromImage(image))
  using(var memory=new MemoryStream()){
   graphics.CopyFromScreen(screen.Left,screen.Top,0,0,image.Size);
   image.Save(memory,System.Drawing.Imaging.ImageFormat.Bmp);
   memory.Position=0;
   using(var stream=new Windows.Storage.Streams.InMemoryRandomAccessStream()){
    using(var writer=new Windows.Storage.Streams.DataWriter(stream)){
     writer.WriteBytes(memory.ToArray());
     await ((IAsyncOperation<uint>)writer.StoreAsync()).Resolve<uint>();
     writer.DetachStream();
    }
    stream.Seek(0);
    var decoder=await Windows.Graphics.Imaging.BitmapDecoder.CreateAsync(stream).Resolve<Windows.Graphics.Imaging.BitmapDecoder>();
    using(var pixels=await decoder.GetSoftwareBitmapAsync(Windows.Graphics.Imaging.BitmapPixelFormat.Bgra8,Windows.Graphics.Imaging.BitmapAlphaMode.Ignore).Resolve<Windows.Graphics.Imaging.SoftwareBitmap>()){
     return await engine.RecognizeAsync(pixels).Resolve<OcrResult>();
    }
   }
  }
 }

 static OcrLine Label(OcrResult panel,params string[] labels){
  foreach(var line in panel.Lines){
   var value=line.Text.ToLowerInvariant().Replace(" ","");
   foreach(string label in labels){
    if(value.Contains(label))return line;
   }
  }
  return null;
 }

 [System.Runtime.InteropServices.DllImport("user32.dll")]
 static extern IntPtr WindowFromPoint(System.Drawing.Point point);
 [System.Runtime.InteropServices.DllImport("user32.dll")]
 static extern uint GetWindowThreadProcessId(IntPtr window,out int pid);
 static bool IsOverlay(System.Drawing.Point point,int[] processes){
  int pid;
  GetWindowThreadProcessId(WindowFromPoint(point),out pid);
  return Array.IndexOf(processes,pid)>=0;
 }
 static void SelectLabel(OcrLine line,System.Drawing.Rectangle screen,int[] processes){
  var rect=line.Words[0].BoundingRect;
  var point=new System.Drawing.Point(screen.Left+(int)(rect.X+rect.Width/2),screen.Top+(int)(rect.Y+rect.Height/2));
  if(!IsOverlay(point,processes))throw new InvalidOperationException();
  System.Windows.Forms.Cursor.Position=point;
  System.Threading.Thread.Sleep(55);
  if(System.Windows.Forms.Cursor.Position!=point || !IsOverlay(point,processes))throw new InvalidOperationException();
  mouse_event(2,0,0,0,UIntPtr.Zero);
  mouse_event(4,0,0,0,UIntPtr.Zero);
 }

 static async Task<string> NavigateOverlay(int[] processes){
  var engine=OcrEngine.TryCreateFromUserProfileLanguages();
  var screen=System.Windows.Forms.Screen.PrimaryScreen.Bounds;
  bool entered=false,selected=false;
  for(int attempt=0;attempt<10;attempt++){
   await Task.Delay(200);
   if(!IsOverlay(new System.Drawing.Point(screen.Left+100,screen.Top+120),processes))continue;
   if(engine!=null){
    var panel=await ReadPanel(engine,screen);
    var replay=Label(panel,"instantreplay","replayinstantané","replayinstantane","インスタントリプレイ");
    var capture=Label(panel,"videocapture","capturevidéo","capturevideo","ビデオキャプチャ");
    var settings=Label(panel,"settings","paramètres","設定");
    var recording=Label(panel,"record","enregistrer","録画","alt+f9");
    var resolution=Label(panel,"resolution","résolution","解像度","bitrate","débit","ビットレート","codec");
    if(resolution!=null && (capture!=null || replay!=null) && (selected || recording==null) && Label(panel,"fps","framerate","quality","qualité","画質","codec","bitrate","débit","ビットレート")!=null)return string.Empty;
    if(!selected && capture!=null && (entered || settings!=null || replay!=null) && capture.Words[0].BoundingRect.Y>55 && capture.Words[0].BoundingRect.X<220){
     SelectLabel(capture,screen,processes);
     selected=true;
     continue;
    }
    if(!entered && !selected && replay!=null && recording!=null && replay.Words[0].BoundingRect.X<180 && replay.Words[0].BoundingRect.Y>60 &&
       Label(panel,"alt+","altf","gallery","galerie","ギャラリー","screenshot","captured’écran")!=null){
     SelectLabel(replay,screen,processes);
     entered=true;
     continue;
    }
   }

  }
  if(selected)return "Video capture selected. Check the NVIDIA overlay.";
  if(entered)return "NVIDIA overlay open · Select Video capture.";
  return "NVIDIA overlay not detected. Check the Alt + Z shortcut.";
 }
 async void ReplaySettings(object sender,RoutedEventArgs args){
  var button=(Button)sender;
  button.IsEnabled=false;
  if(playing)Pause();
  try{
   var ids=new System.Collections.Generic.List<int>();
   foreach(var process in System.Diagnostics.Process.GetProcessesByName("NVIDIA Overlay")){
    using(process)ids.Add(process.Id);
   }
   if(ids.Count==0){
    status.Text="Enable the overlay in NVIDIA App → Settings and try again.";
    var appPath=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
     @"NVIDIA Corporation\NVIDIA App\CEF\NVIDIA app.exe");
    if(File.Exists(appPath))System.Diagnostics.Process.Start(appPath);
    return;
   }
   status.Text="Opening NVIDIA capture settings…";
   System.Windows.Forms.SendKeys.SendWait("%z");
   status.Text=await Task.Run(()=>NavigateOverlay(ids.ToArray()));
  }catch(Exception){
   status.Text="Use the NVIDIA shortcut (Alt + Z by default), then Settings → Video capture.";
  }finally{
   button.IsEnabled=true;
  }
 }

 [DllImport("dwmapi.dll")]
 static extern int DwmSetWindowAttribute(IntPtr window,int attribute,ref int value,int size);

 void SetupTitleBar(){
  Find<Button>("Replay").Click+=ReplaySettings;
  var chrome=new WindowChrome {
   CaptionHeight=72,
   ResizeBorderThickness=new Thickness(6),
   GlassFrameThickness=new Thickness(0),
   CornerRadius=new CornerRadius(8),
   UseAeroCaptionButtons=false
  };
  WindowChrome.SetWindowChrome(w,chrome);
  w.SourceInitialized+=delegate{
   const int cornerPreference=33, borderColor=34;
   int round=2;
   var handle=new System.Windows.Interop.WindowInteropHelper(w).Handle;
   if(DwmSetWindowAttribute(handle,cornerPreference,ref round,sizeof(int))>=0){
    // Extending the frame by one pixel lets DWM round the HWND instead of clipping a WPF region.
    chrome.GlassFrameThickness=new Thickness(1);
    int edge=0x00292929;
    DwmSetWindowAttribute(handle,borderColor,ref edge,sizeof(int));
   }
  };
  WindowChrome.SetIsHitTestVisibleInChrome(Find<StackPanel>("WindowTools"),true);
  Find<Button>("Minimize").Click+=delegate{SystemCommands.MinimizeWindow(w);};
  Find<Button>("CloseWindow").Click+=delegate{w.Close();};
  var maximize=Find<Button>("Maximize");
  maximize.Click+=delegate{
   if(w.WindowState==WindowState.Maximized)SystemCommands.RestoreWindow(w);
   else SystemCommands.MaximizeWindow(w);
  };
  w.StateChanged+=delegate{
   bool full=w.WindowState==WindowState.Maximized;
   var frame=Find<Border>("WindowFrame");
   frame.CornerRadius=new CornerRadius(full ? 0 : 8);
   frame.BorderThickness=new Thickness(full ? 0 : 1);
   maximize.Content=full ? "\uE923" : "\uE922";
   maximize.ToolTip=full ? "Restore" : "Maximize";
  };
 }

 void Init(){
 w=(Window)XamlReader.Parse(Layout); video=Find<MediaElement>("Video");  open=Find<Button>("Open"); play=Find<Button>("Play"); save=Find<Button>("Save");  name=Find<TextBlock>("NameLabel"); status=Find<TextBlock>("Status"); time=Find<TextBlock>("Time"); marks=Find<TextBlock>("Marks");
 SetupTitleBar();
 SetupInfo();
 SetupExplorer();
 fpsButton=Find<Button>("Fps");
 SetRate(0,false);
 fpsButton.Click+=delegate{ShowRates();};
 Find<Button>("CancelExport").Click+=delegate{if(cancelExport!=null)cancelExport.Cancel();};
 SetupPreviewVolume();
 SetupMotion();
 quality=Find<Button>("Quality");
 SetQuality(0);
 quality.Click+=delegate{ShowQualityMenu();};
 open.Click+=delegate{ChooseClip();};
 Find<Border>("PreviewArea").MouseLeftButtonUp+=(sender,e)=>{
  e.Handled=true;
  if(busy || drag!=Drag.None)return;
  if(clip==null)ChooseClip();
  else Toggle();
 };
 w.AllowDrop=true; w.Drop+=(s,e)=>{if(!busy && e.Data.GetDataPresent(DataFormats.FileDrop)){var files=(string[])e.Data.GetData(DataFormats.FileDrop);if(files.Length==1)Load(files[0]);}};
 play.Click+=delegate{Toggle();}; SetupTimeline(); save.Click+=delegate{Save();};

 w.Closed+=delegate{playbackTimer.Stop();if(analysis!=null)analysis.Cancel();};
 playbackTimer.Tick+=delegate{
  position=ClampToSelection(video.Position.TotalSeconds);
  if(position>=right){Pause();position=right;ShowFrame();}
  Draw();
 };
 w.PreviewKeyDown+=(s,e)=>{if(clip==null||busy)return;
  if(e.Key==System.Windows.Input.Key.C && System.Windows.Input.Keyboard.Modifiers==System.Windows.Input.ModifierKeys.None){
   if(!e.IsRepeat)Cut(false);
   e.Handled=true;
   return;
  }
  if(e.Key==System.Windows.Input.Key.Z && System.Windows.Input.Keyboard.Modifiers==System.Windows.Input.ModifierKeys.Control){
   if(!e.IsRepeat)Cut(true);
   e.Handled=true;
   return;
  }
  switch(e.Key){case System.Windows.Input.Key.I:Mark(true);break;case System.Windows.Input.Key.O:Mark(false);break;case System.Windows.Input.Key.Space:Toggle();break;default:return;}e.Handled=true;};
 w.Closing+=(s,e)=>{if(busy || installing)e.Cancel=true;}; Refresh();
 }
 readonly DispatcherTimer playbackTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(30)};
 void Pause(){playbackTimer.Stop();video.Pause();playing=false;play.Content="Play";}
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
 void SetupPreviewVolume(){
  var slider=Find<Slider>("PreviewVolume");
  var mute=Find<Button>("Mute");
  var percent=Find<TextBlock>("Percent");
  double previous=slider.Value;
  Action update=delegate{
   // Only the WPF player is affected. Export reads the original MediaClip.
   video.Volume=slider.Value/100.0;
   percent.Text=slider.Value.ToString("0")+" %";
   mute.ToolTip=slider.Value==0 ? "Unmute preview" : "Mute preview";
   mute.Content=slider.Value==0 ? "\uE74F" : slider.Value<34 ? "\uE993" : slider.Value<67 ? "\uE994" : "\uE995";
   if(slider.Value>0)previous=slider.Value;
  };
  slider.ValueChanged+=delegate{update();};
  mute.Click+=delegate{slider.Value=slider.Value>0 ? 0 : previous;};
  update();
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
 void Toggle(){
  if(drag!=Drag.None)return;
  if(playing){
   Pause();
  }else{
   if(position<left||position>=right-.001){
    position=left;
    ShowFrame();
   }
   Draw();
   video.Play();
   playing=true;
   playbackTimer.Start();
   play.Content="Pause";
  }
  ShowPlaybackBadge();
 }
 void Refresh(){
  Find<StackPanel>("Editor").Visibility=clip==null ? Visibility.Collapsed : Visibility.Visible;
  open.Visibility=clip==null ? Visibility.Collapsed : Visibility.Visible;
  open.IsEnabled=!busy;
  Find<Button>("Explorer").IsEnabled=!busy && !installing;
  Find<Button>("Uninstall").IsEnabled=!busy && !installing;
  fpsButton.IsEnabled=quality.IsEnabled=play.IsEnabled=rail.IsEnabled=save.IsEnabled=clip!=null&&!busy;
  rail.Opacity=rail.IsEnabled ? 1 : .35;
  Draw();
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
 void TestTimeline(){
  new System.Windows.Interop.WindowInteropHelper(w).EnsureHandle();
  var menu=(ContextMenu)XamlReader.Parse(QualityLayout);
  menu.Items.Add(new MenuItem{Header="Source",Tag="1920 × 1080",IsChecked=true});
  menu.Items.Add(new MenuItem{Header="720p",Tag="1280 × 720"});
  menu.Measure(new System.Windows.Size(300,300));
  menu.Arrange(new System.Windows.Rect(0,0,menu.DesiredSize.Width,menu.DesiredSize.Height));
  menu.UpdateLayout();
  var previewImage=new System.Windows.Media.Imaging.RenderTargetBitmap(270,150,96,96,PixelFormats.Pbgra32);
  previewImage.Render(menu);
  var previewPng=new System.Windows.Media.Imaging.PngBitmapEncoder();
  previewPng.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(previewImage));
  using(var stream=File.Create("work/quality.png"))previewPng.Save(stream);
  var root=(FrameworkElement)w.Content;
  root.Measure(new System.Windows.Size(970,720));
  root.Arrange(new System.Windows.Rect(0,0,970,720));
  root.UpdateLayout();
  var bitmap=new System.Windows.Media.Imaging.RenderTargetBitmap(970,720,96,96,PixelFormats.Pbgra32);
  bitmap.Render(root);
  var png=new System.Windows.Media.Imaging.PngBitmapEncoder();
  png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
  using(var stream=File.Create("work/home.png"))png.Save(stream);
  if(WindowChrome.GetWindowChrome(w).UseAeroCaptionButtons ||
     WindowChrome.GetWindowChrome(w).CornerRadius.TopLeft!=8 ||
     Find<Border>("WindowFrame").BorderThickness.Left!=1 ||
     Find<Button>("Maximize").Width!=46 ||
     !WindowChrome.GetIsHitTestVisibleInChrome(open) ||
     !WindowChrome.GetIsHitTestVisibleInChrome(Find<Button>("Replay")) ||
     !Directory.Exists(ClipPicker().InitialDirectory))throw new Exception("Window or picker");
  Find<StackPanel>("Editor").Visibility=Visibility.Visible;
  var slider=Find<Slider>("PreviewVolume");
  var mute=Find<Button>("Mute");
  slider.Value=23;
  mute.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  if(video.Volume!=0)throw new Exception("Mute");
  mute.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  if(Math.Abs(video.Volume-.23)>.001)throw new Exception("Restore volume");
  root.Measure(new System.Windows.Size(760,500));
  root.Arrange(new System.Windows.Rect(0,0,760,500));
  root.UpdateLayout();
  var controls=new System.Windows.Media.Imaging.RenderTargetBitmap(760,500,96,96,PixelFormats.Pbgra32);
  controls.Render(root);
  var image=new System.Windows.Media.Imaging.PngBitmapEncoder();
  image.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(controls));
  using(var stream=File.Create("work/controls16.png"))image.Save(stream);
  rail.Arrange(new System.Windows.Rect(0,0,640,48));
  total=right=60;
  position=40;Cut(false);
  position=20;Cut(false);
  if(Boundaries().Count!=4 || Boundaries()[1]!=20)throw new Exception("Cuts");
  Cut(true);
  if(Boundaries().Count!=3 || Boundaries()[1]!=40)throw new Exception("Undo");
  Cut(true);
  drag=Drag.Position;
  MoveTo(270);
  double playhead=Canvas.GetLeft(cursor);
  drag=Drag.Start;
  MoveTo(120);
  if(position!=25 || PreviewPosition!=10 || Canvas.GetLeft(cursor)!=playhead)throw new Exception("Start grip moved the playhead");
  drag=Drag.End;
  MoveTo(420);
  if(left!=10||right!=40||position!=25||PreviewPosition!=40||Canvas.GetLeft(cursor)!=playhead||selection.Width!=300)throw new Exception("Timeline");
  MoveTo(20);
  if(right<=left || Canvas.GetLeft(cursor)!=Pixel(right)-1 || time.Text!=Clock(right))
   throw new Exception("Playhead escaped past the end grip");
  MoveTo(420);
  if(Canvas.GetLeft(cursor)!=playhead)throw new Exception("Playhead did not return when the range expanded");
  FinishTimelineDrag();
  if(PreviewPosition!=25)throw new Exception("Preview did not return to playhead");
  drag=Drag.Start;
  MoveTo(320);
  if(Canvas.GetLeft(cursor)!=Pixel(left)-1 || PreviewPosition!=left)
   throw new Exception("Playhead escaped before the start grip");
  FinishTimelineDrag();
  if(position!=left || PreviewPosition!=left)throw new Exception("Playhead was not moved to the new start");
  drag=Drag.Position;
  MoveTo(370);
  FinishTimelineDrag();
  drag=Drag.End;
  MoveTo(340);
  FinishTimelineDrag();
  if(position!=right || PreviewPosition!=right)throw new Exception("Playhead was not moved to the new end");
  drag=Drag.Position;
  MoveTo(620);
  if(position!=right || PreviewPosition!=right)throw new Exception("Seek beyond selection end");
  MoveTo(20);
  if(position!=left || PreviewPosition!=left)throw new Exception("Seek before selection start");
  FinishTimelineDrag();
  clip=MediaClip.CreateFromColor(Windows.UI.Colors.Gray,TimeSpan.FromSeconds(60));
  var area=Find<Border>("PreviewArea");
  foreach(bool expected in new[]{true,false}){
   var click=new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice,Environment.TickCount,System.Windows.Input.MouseButton.Left);
   click.RoutedEvent=UIElement.MouseLeftButtonUpEvent;
   area.RaiseEvent(click);
   var icon=Find<UIElement>(expected ? "PlayIcon" : "PauseIcon");
   var badge=Find<Grid>("PlaybackBadge");
   if(icon.Visibility!=Visibility.Visible || !badge.RenderTransform.HasAnimatedProperties || badge.IsHitTestVisible)
    throw new Exception("Playback badge");
   if(playing!=expected || !click.Handled)throw new Exception("Preview playback");
  }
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

 void OpenPreview(string file){
  // A fresh player guarantees a new MediaOpened event even for an identical URI.
  preview.Stop();
  var parent=(Grid)video.Parent;
  double volume=video.Volume;
  video.Close();
  parent.Children.Remove(video);
  var player=new MediaElement{
   Stretch=Stretch.Uniform,LoadedBehavior=MediaState.Manual,
   UnloadedBehavior=MediaState.Close,ScrubbingEnabled=true,Volume=volume
  };
  video=player;
  parent.Children.Insert(0,player);
  player.MediaOpened+=delegate{
   if(player==video)FadeInVideo();
  };
  player.MediaEnded+=delegate{if(player==video)Pause();};
  player.MediaFailed+=delegate{
   if(player!=video)return;
   FadeInVideo();
   Pause();
   status.Text="Preview unavailable. Check the video codec installed on Windows.";
  };
  player.Source=new Uri(file);
  player.Play();
  player.Pause();
 }

 const string LegacyVerb=@"Software\Classes\SystemFileAssociations\video\shell\RareCut.Cutter";
 // Windows 10 has no package menu: the same entry is a plain registry verb, one per video type.
 const int FirstWindows11Build=22000;
 static string ClassicVerb(string extension){return @"Software\Classes\SystemFileAssociations\"+extension+@"\shell\RareCut.Cutter";}
 static bool UsesClassicMenu {
  get {
   int build;
   string current=Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion","CurrentBuildNumber",null) as string;
   return Int32.TryParse(current,out build) && build<FirstWindows11Build;
  }
 }
 const string ExplorerSettings=@"Software\RareCut\Explorer";
 const string ExplorerPackageFamily="RareCut.CutterExplorer_yd74j38arpjq0";
 const string ExplorerCommandTitle="Trim with Rare Cutter";
 static readonly Version ExplorerPackageVersion=new Version(1,21,3,0);
 bool installing;

 [DllImport("shell32.dll")]
 static extern void SHChangeNotify(int eventId,uint flags,IntPtr item1,IntPtr item2);

 static bool HasExplorerAction(){
  using(var key=Registry.CurrentUser.OpenSubKey(ExplorerSettings)){
   var exe=key==null ? null : key.GetValue("Executable") as string;
   return File.Exists(exe) && HasExplorerMenu();
  }
 }

 static bool HasExplorerMenu(){return UsesClassicMenu ? HasClassicMenu() : HasExplorerPackage();}

 static bool HasClassicMenu(){
  foreach(var extension in VideoExtensions)
   using(var key=Registry.CurrentUser.OpenSubKey(ClassicVerb(extension)+@"\command"))if(key==null)return false;
  return true;
 }

 static void InstallClassicMenu(string exe){
  foreach(var extension in VideoExtensions){
   using(var verb=Registry.CurrentUser.CreateSubKey(ClassicVerb(extension))){
    verb.SetValue("MUIVerb",ExplorerCommandTitle);
    verb.SetValue("Icon","\""+exe+"\",0");
    verb.SetValue("MultiSelectModel","Single");
    using(var command=verb.CreateSubKey("command"))command.SetValue("","\""+exe+"\" \"%1\"");
   }
  }
 }

 static void RemoveClassicMenu(){
  foreach(var extension in VideoExtensions)Registry.CurrentUser.DeleteSubKeyTree(ClassicVerb(extension),false);
 }

 static bool HasExplorerPackage(){
  var manager=new Windows.Management.Deployment.PackageManager();
  foreach(var package in manager.FindPackagesForUser("",ExplorerPackageFamily)){
   var version=package.Id.Version;
   if(new Version(version.Major,version.Minor,version.Build,version.Revision)>=ExplorerPackageVersion &&
      package.Status.VerifyIsOK())return true;
  }
  return false;
 }

 static readonly string[] VideoExtensions={".mp4",".mkv",".mov",".m4v"};
 static void RegisterOpenWith(string exe){
  const string progId="RareCut.Video";
  string command="\""+exe+"\" \"%1\"";
  using(var app=Registry.CurrentUser.CreateSubKey(@"Software\Classes\Applications\"+Path.GetFileName(exe))){
   app.SetValue("FriendlyAppName","Rare Cutter");
   using(var open=app.CreateSubKey(@"shell\open\command"))open.SetValue("",command);
   using(var supported=app.CreateSubKey("SupportedTypes")){
    foreach(var extension in VideoExtensions)supported.SetValue(extension,"");
   }
  }
  using(var key=Registry.CurrentUser.CreateSubKey(@"Software\Classes\"+progId)){
   key.SetValue("","Rare Cutter");
   key.SetValue("FriendlyTypeName","Rare Cutter");
   using(var open=key.CreateSubKey(@"shell\open\command"))open.SetValue("",command);
  }
  foreach(var extension in VideoExtensions){
   using(var types=Registry.CurrentUser.CreateSubKey(@"Software\Classes\"+extension+@"\OpenWithProgids"))
    types.SetValue(progId,new byte[0],RegistryValueKind.None);
  }
 }

 static string PowerShellPath {
  get { return Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe"); }
 }
 static string Literal(string value){return "'"+value.Replace("'","''")+"'";}
 static string PSArguments(string script){
  return "-NoProfile -NonInteractive -EncodedCommand "+
   Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(script));
 }
 static string AppPath {get{return typeof(RareCut).Assembly.Location;}}
 static string InstallRoot {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","RareCut");}}
 static bool Installed {get{return String.Equals(AppPath,Path.Combine(InstallRoot,"app","RareCut.exe"),StringComparison.OrdinalIgnoreCase);}}

 static string ExplorerExecutable(string folder){
  if(Installed)return AppPath;
  string build=typeof(RareCut).Module.ModuleVersionId.ToString("N");
  var buildFolder=Path.Combine(folder,build);
  Directory.CreateDirectory(buildFolder);
  var exe=Path.Combine(buildFolder,"RareCut.exe");
  if(!File.Exists(exe)){
   var temp=Path.Combine(buildFolder,Guid.NewGuid().ToString("N")+".tmp");
   try{
    File.Copy(AppPath,temp);
    try{File.Move(temp,exe);}
    catch(IOException){if(!File.Exists(exe))throw;}
   }finally{if(File.Exists(temp))File.Delete(temp);}
  }

  return exe;
 }

 static void InstallExplorerAction(){
  var folder=InstallRoot;
  var exe=ExplorerExecutable(folder);
  RegisterOpenWith(exe);
  using(var key=Registry.CurrentUser.CreateSubKey(ExplorerSettings))key.SetValue("Executable",exe);
  try{
   if(UsesClassicMenu)InstallClassicMenu(exe);
   else{
    if(!HasExplorerPackage())InstallExplorerPackage(folder);
    RemoveClassicMenu();   // left by a Windows 10 that became Windows 11
   }
   Registry.CurrentUser.DeleteSubKeyTree(LegacyVerb,false);
  }finally{
   SHChangeNotify(0x08000000,0,IntPtr.Zero,IntPtr.Zero);
  }
 }

 static void InstallExplorerPackage(string folder){
  string package=Path.Combine(folder,"CutterMenu-"+ExplorerPackageVersion+"-"+Guid.NewGuid().ToString("N")+".msix");
  try{
   using(var stream=typeof(RareCut).Assembly.GetManifestResourceStream("CutterMenu.msix"))
   using(var target=new FileStream(package,FileMode.CreateNew))stream.CopyTo(target);

   string log=Path.Combine(folder,"menu-install-"+Guid.NewGuid().ToString("N")+".log");
   string script="$ErrorActionPreference='Stop'; try { "+
    "Add-AppxPackage -Path "+Literal(package)+" -AllowUnsigned; exit 0 "+
    "} catch { ($_ | Out-String).Trim() | Set-Content -LiteralPath "+Literal(log)+"; exit 1 }";
   var command=new System.Diagnostics.ProcessStartInfo(PowerShellPath,PSArguments(script)){
    Verb="runas",UseShellExecute=true,WindowStyle=System.Diagnostics.ProcessWindowStyle.Hidden
   };
   using(var process=System.Diagnostics.Process.Start(command)){
    process.WaitForExit();
    if(process.ExitCode!=0){
     if(File.Exists(log))throw new IOException(File.ReadAllText(log).Trim()+" (See "+log+")");
     throw new IOException("Windows rejected the package.");
    }
   }
   if(!HasExplorerPackage())throw new IOException("The menu package is missing from this Windows account.");
  }finally{
   try{File.Delete(package);}
   catch(IOException){}
   catch(UnauthorizedAccessException){}
  }
 }

 static readonly Version AppVersion=typeof(RareCut).Assembly.GetName().Version;
 const string UpdateRepo="1600miai-cmyk/rare-cutter";
 sealed class ReleaseAsset {
  public string name {get;set;}
  public string digest {get;set;}
  public long size {get;set;}
 }
 sealed class Release {
  public string tag_name {get;set;}
  public ReleaseAsset[] assets {get;set;}
  public Version Version;
  public ReleaseAsset Installer;
 }
 static System.Net.HttpWebRequest UpdateRequest(string url){
  System.Net.ServicePointManager.SecurityProtocol=System.Net.SecurityProtocolType.Tls12;
  var request=System.Net.WebRequest.CreateHttp(url);
  request.UserAgent="RareCut/"+AppVersion;
  request.Timeout=request.ReadWriteTimeout=30000;
  return request;
 }

 static Release LatestRelease(){
  var request=UpdateRequest("https://api.github.com/repos/"+UpdateRepo+"/releases/latest");
  request.Accept="application/vnd.github+json";
  request.AllowAutoRedirect=false;
  using(var response=request.GetResponse())
  using(var reader=new StreamReader(response.GetResponseStream())){
   var parser=new System.Web.Script.Serialization.JavaScriptSerializer();
   var release=parser.Deserialize<Release>(reader.ReadToEnd());
   Version version;
   if(release==null || String.IsNullOrEmpty(release.tag_name) ||
      !Version.TryParse(release.tag_name.TrimStart('v'),out version) || release.tag_name!="v"+version)
    throw new InvalidDataException("Unknown release version.");
   release.Version=version;
   if(version<=AppVersion)return null;
   string name="RareCut-Setup-v"+version+".exe";
   var asset=Array.Find(release.assets ?? new ReleaseAsset[0],a=>a.name==name);
   if(asset==null || asset.size<=0 || asset.size>512L*1024*1024 || asset.digest==null ||
      !System.Text.RegularExpressions.Regex.IsMatch(asset.digest,@"\Asha256:[0-9a-f]{64}\z"))
    throw new InvalidDataException("No verifiable installer for this release.");
   release.Installer=asset;
   return release;
  }
 }

 sealed class UpdateFile : IDisposable {
  readonly string file;
  FileStream verified;
  bool launched;
  public UpdateFile(Release release,IProgress<int> progress,CancellationToken token){
   var asset=release.Installer;
   file=Path.Combine(Path.GetTempPath(),"RareCut-"+Guid.NewGuid().ToString("N"),asset.name);
   Directory.CreateDirectory(Path.GetDirectoryName(file));
   try{
    var request=UpdateRequest("https://github.com/"+UpdateRepo+"/releases/download/"+release.tag_name+"/"+asset.name);
    using(token.Register(request.Abort))
    using(var response=request.GetResponse()){
     var uri=response.ResponseUri;
     if(uri.Scheme!="https" || (uri.Host!="github.com" && !uri.Host.EndsWith(".githubusercontent.com",StringComparison.OrdinalIgnoreCase)))
      throw new InvalidDataException("Unexpected download host.");
     using(var input=response.GetResponseStream())
     using(var output=new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
      var buffer=new byte[81920];
      int n,last=-1;
      while((n=input.Read(buffer,0,buffer.Length))>0){
       token.ThrowIfCancellationRequested();
       if(output.Position+n>asset.size)throw new InvalidDataException("Unexpected installer size.");
       output.Write(buffer,0,n);
       int percent=(int)(100*output.Position/asset.size);
       if(percent!=last){progress.Report(percent);last=percent;}
      }
      if(output.Position!=asset.size)throw new InvalidDataException("Incomplete download.");
     }
    }
    // Keep the verified file read-locked until the installer starts.
    verified=File.OpenRead(file);
    using(var hash=System.Security.Cryptography.SHA256.Create()){
     string digest="sha256:"+BitConverter.ToString(hash.ComputeHash(verified)).Replace("-","");
     if(!String.Equals(digest,asset.digest,StringComparison.OrdinalIgnoreCase))
      throw new InvalidDataException("Installer verification failed.");
    }
   }catch{Dispose();throw;}
  }
  public void Launch(){
   using(var process=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(file){
    Arguments="/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP- /NOCANCEL /NOCLOSEAPPLICATIONS /FROMAPP=1 /RARECUTPID="+System.Diagnostics.Process.GetCurrentProcess().Id,
    UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(file)
   })){
    if(process==null)throw new IOException("Cannot start setup.");
    launched=true;
   }
  }
  public void Dispose(){
   if(verified!=null)verified.Dispose();
   if(launched)return;
   try{File.Delete(file);Directory.Delete(Path.GetDirectoryName(file));}
   catch(IOException){}
   catch(UnauthorizedAccessException){}
  }
 }

 void SetupUpdates(){
  var check=Find<Button>("CheckUpdates");
  var cancel=Find<Button>("CancelUpdate");
  var message=Find<TextBlock>("InfoMessage");
  Release release=null;
  CancellationTokenSource download=null;
  bool closed=false;
  w.Closed+=delegate{closed=true;};
  cancel.Click+=delegate{
   if(download!=null){
    cancel.IsEnabled=false;
    message.Text="Cancelling…";
    download.Cancel();
   }
  };
  check.Click+=async delegate{
   if(!check.IsEnabled)return;
   check.IsEnabled=false;
   try{
    if(release==null){
     message.Text="Checking GitHub…";
     release=await Task.Run(()=>LatestRelease());
     message.Text=release==null ? "Rare Cutter is up to date." :
      "Version "+release.Version+" available · "+(release.Installer.size/1000000.0).ToString("0.0")+
      " MB. Update will restart Rare Cutter. Unsaved edits will be lost.";
     return;
    }
    if(busy || installing){
     message.Text="Finish the current task first. Update restarts Rare Cutter and discards unsaved edits.";
     return;
    }
    download=new CancellationTokenSource();
    var token=download.Token;
    busy=true;
    Refresh();
    cancel.IsEnabled=true;
    cancel.Visibility=Visibility.Visible;
    check.Content="Downloading…";
    check.ToolTip=null;
    message.Text="Downloading version "+release.Version+"… Rare Cutter will restart automatically.";
    var progress=new Progress<int>(value=>{
     if(download!=null && !token.IsCancellationRequested)
      check.Content=value==100 ? "Verifying…" : "Downloading "+value+"%";
    });
    using(var ready=await Task.Run(()=>new UpdateFile(release,progress,token))){
     token.ThrowIfCancellationRequested();
     cancel.IsEnabled=false;
     check.Content="Updating…";
     ready.Launch();
    }
    busy=false;
    w.Close();
   }catch(Exception e){
    bool cancelled=download!=null && download.IsCancellationRequested;
    release=null;
    message.Text=cancelled ? "Update cancelled." : "Update failed · "+e.Message;
   }finally{
    if(download!=null){
     download.Dispose();
     download=null;
     busy=false;
     if(!closed)Refresh();
    }
    cancel.Visibility=Visibility.Collapsed;
    check.Content=release==null ? "Check for updates" : "Update";
    check.ToolTip=release==null ? "Check GitHub for newer versions" : "Download, install and restart Rare Cutter";
    check.IsEnabled=true;
   }
  };
 }
 void SetupInfo(){
  var info=Find<System.Windows.Controls.Primitives.ToggleButton>("Info");
  var panel=Find<System.Windows.Controls.Primitives.Popup>("InfoPanel");
  WindowChrome.SetIsHitTestVisibleInChrome(info,true);
  Find<TextBlock>("InfoVersion").Text="Version "+AppVersion.ToString(2);
  panel.Opened+=delegate{Reveal(Find<Border>("InfoCard"),true);};
  w.Deactivated+=delegate{panel.IsOpen=false;};
  w.PreviewKeyDown+=(s,e)=>{
   if(panel.IsOpen && e.Key==System.Windows.Input.Key.Escape){panel.IsOpen=false;e.Handled=true;}
  };
  SetupUpdates();
  Find<Button>("Uninstall").Click+=async delegate{
   if(busy || installing)return;
   panel.IsOpen=false;
   if(MessageBox.Show(w,"Remove the Rare Cutter right-click command and Open with entries for this account? "+
     "Your portable EXEs and videos will stay on disk.","Uninstall Rare Cutter integration",
     MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
   installing=true;
   Refresh();
   try{
    await Task.Run((Action)RemoveExplorerAction);
    status.Text="Rare Cutter integration removed.";
   }catch(Exception e){status.Text="Uninstall failed · "+e.Message;}
   finally{
    installing=false;
    Refresh();
    RefreshExplorerButton(Find<Button>("Explorer"));
   }
  };
 }

 static void RemoveExplorerPackage(){
  string script="$ErrorActionPreference='Stop'; Get-AppxPackage -Name 'RareCut.CutterExplorer' | "+
   "Where-Object { $_.PackageFamilyName -eq "+Literal(ExplorerPackageFamily)+" } | Remove-AppxPackage";
  var command=new System.Diagnostics.ProcessStartInfo(PowerShellPath,PSArguments(script)){
   UseShellExecute=false,CreateNoWindow=true
  };
  using(var process=System.Diagnostics.Process.Start(command)){
   process.WaitForExit();
   if(process.ExitCode!=0 || HasExplorerPackage())throw new IOException("Windows could not remove the Explorer package.");
  }
 }

 static void RemoveExplorerAction(){
  if(!UsesClassicMenu)RemoveExplorerPackage();
  RemoveClassicMenu();
  var user=Registry.CurrentUser;
  foreach(var extension in VideoExtensions){
   using(var key=user.OpenSubKey(@"Software\Classes\"+extension+@"\OpenWithProgids",true))
    if(key!=null)key.DeleteValue("RareCut.Video",false);
  }
  const string apps=@"Software\Classes\Applications\";
  var root=InstallRoot+"\\";
  using(var entries=user.OpenSubKey(apps.TrimEnd('\\'))){
   if(entries!=null)foreach(string name in entries.GetSubKeyNames()){
    if(!System.Text.RegularExpressions.Regex.IsMatch(name,@"^(RareCut|Cutter-[a-fA-F0-9]{32})\.exe$"))continue;
    using(var key=user.OpenSubKey(apps+name+@"\shell\open\command")){
     string value=key==null ? null : key.GetValue("") as string;
     if(value==null || !value.StartsWith("\""+root,StringComparison.OrdinalIgnoreCase))continue;
    }
    user.DeleteSubKeyTree(apps+name,false);
   }
  }
  user.DeleteSubKeyTree(@"Software\Classes\RareCut.Video",false);
  user.DeleteSubKeyTree(LegacyVerb,false);
  user.DeleteSubKeyTree(ExplorerSettings,false);
  SHChangeNotify(0x08000000,0,IntPtr.Zero,IntPtr.Zero);
 }

 void SetupExplorer(){
  var button=Find<Button>("Explorer");
  button.Content="Install right-click";
  RefreshExplorerButton(button);
  button.ToolTip="Install or update “"+ExplorerCommandTitle+"” in the Windows right-click menu.";
  button.Click+=async delegate{
   if(installing || busy)return;
   installing=true;
   button.IsEnabled=false;
   button.Content="Installing…";
   try{
    await Task.Run((Action)InstallExplorerAction);
    status.Text=clip==null ? String.Empty : "Ready · Right-click a video → "+ExplorerCommandTitle;
   }catch(Exception e){
    status.Text="Could not set up "+ExplorerCommandTitle+" · "+e.Message;
   }finally{
    installing=false;
    button.IsEnabled=!busy;
    RefreshExplorerButton(button);
   }
  };
 }
 async void RefreshExplorerButton(Button button){
  bool ready=false;
  try{ready=await Task.Run((Func<bool>)HasExplorerAction);}
  catch(Exception){}   // Windows cannot tell: offer to install it, never close the app
  if(!button.Dispatcher.HasShutdownStarted)
   await button.Dispatcher.InvokeAsync(()=>{
    if(!installing)button.Content=ready ? "Update right-click" : "Install right-click";
   });
 }
 void FadeInVideo(){
  var veil=Find<Border>("VideoVeil");
  veil.BeginAnimation(UIElement.OpacityProperty,null);
  veil.Opacity=0;
  if(SystemParameters.ClientAreaAnimation){
   veil.BeginAnimation(UIElement.OpacityProperty,Ease(1,0,500,50));
  }
 }

 async void Load(string file){
  if(busy)return;
  busy=true;
  Pause();
  Refresh();
  try{
   var next=await MediaClip.CreateFromFileAsync(await StorageFile.GetFileFromPathAsync(file).Resolve<StorageFile>()).Resolve<MediaClip>();
   if(next.OriginalDuration.TotalSeconds<=0)throw new Exception("Unknown video duration.");
   HideFeedback();
   bool first=clip==null;
   await LeavePage();
   clip=next;
   cuts.Clear();
   SetQuality(0);
   SetRate(0,false);
   ShowEditor(first);
   Find<Viewbox>("EmptyState").Visibility=Visibility.Collapsed;
   path=file;
   left=position=0;
   right=total=clip.OriginalDuration.TotalSeconds;
   DrawCuts();
   var veil=Find<Border>("VideoVeil");
   veil.BeginAnimation(UIElement.OpacityProperty,null);
   veil.Opacity=1;
   OpenPreview(file);
   name.Text=Path.GetFileName(file);
   status.Text=Hint;
   Analyze(file,total);
  }catch(Exception e){
   if(clip==null)ShowHome();
   status.Text="Could not open clip · "+e.Message;
  }finally{
   busy=false;
   Refresh();
  }
 }

 const string UiFont="Helvetica Neue, Helvetica, Arial";
 const string QualityLayout=@"<ContextMenu xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
 xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' FontFamily='"+UiFont+@"' FontSize='13'
 Placement='Top' VerticalOffset='-6' HasDropShadow='False'>
  <ContextMenu.Template>
   <ControlTemplate TargetType='ContextMenu'>
    <Border Background='White' CornerRadius='16' Padding='10,10,10,12' Width='246' Margin='8,8,8,12'>
     <Border.Effect><DropShadowEffect BlurRadius='14' ShadowDepth='4' Opacity='.42'/></Border.Effect>
     <StackPanel>
      <TextBlock Foreground='Black' FontSize='14' FontWeight='Bold' Margin='5,2,0,8'>Export quality</TextBlock>
      <ItemsPresenter/>
     </StackPanel>
    </Border>
   </ControlTemplate>
  </ContextMenu.Template>
  <ContextMenu.ItemContainerStyle>
   <Style TargetType='MenuItem'>
    <Setter Property='Template'>
     <Setter.Value>
      <ControlTemplate TargetType='MenuItem'>
       <Border x:Name='Row' CornerRadius='11' Background='#F4F4F4' Padding='11,0' Height='34' Margin='0,2' Cursor='Hand'>
        <Grid VerticalAlignment='Center'>
         <Grid.ColumnDefinitions><ColumnDefinition Width='*'/><ColumnDefinition Width='Auto'/><ColumnDefinition Width='24'/></Grid.ColumnDefinitions>
         <TextBlock x:Name='Label' Text='{TemplateBinding Header}' Foreground='Black' FontWeight='Bold'/>
         <TextBlock x:Name='SizeLabel' Grid.Column='1' Text='{TemplateBinding Tag}' Foreground='#555555'/>
         <Path x:Name='Tick' Grid.Column='2' Visibility='Hidden' HorizontalAlignment='Right' VerticalAlignment='Center'
          Stroke='White' StrokeThickness='2' StrokeLineJoin='Round' Data='M0,5 L4,9 12,1'/>
        </Grid>
       </Border>
       <ControlTemplate.Triggers>
        <Trigger Property='IsHighlighted' Value='True'><Setter TargetName='Row' Property='Background' Value='#DFDFDF'/></Trigger>
        <Trigger Property='IsChecked' Value='True'>
         <Setter TargetName='Row' Property='Background' Value='Black'/>
         <Setter TargetName='Label' Property='Foreground' Value='White'/>
         <Setter TargetName='SizeLabel' Property='Foreground' Value='#E6E6E6'/>
         <Setter TargetName='Tick' Property='Visibility' Value='Visible'/>
        </Trigger>
       </ControlTemplate.Triggers>
      </ControlTemplate>
     </Setter.Value>
    </Setter>
   </Style>
  </ContextMenu.ItemContainerStyle>
 </ContextMenu>";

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
  var menu=(ContextMenu)XamlReader.Parse(QualityLayout.Replace("Export quality","Frames per second"));
  menu.PlacementTarget=fpsButton;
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
  menu.Opened+=delegate{Reveal((FrameworkElement)VisualTreeHelper.GetChild(menu,0));};
  menu.IsOpen=true;
 }

 // Reads what tools/pack-engine.ps1 writes: [packed size][original size][data], compressed by Windows itself.
 sealed class Unpacker : IDisposable {
  const int Lzms=5,LargestBlock=64*1024*1024;
  [DllImport("cabinet.dll",SetLastError=true)]
  static extern bool CreateDecompressor(int algorithm,IntPtr allocation,out IntPtr handle);
  [DllImport("cabinet.dll",SetLastError=true)]
  static extern bool Decompress(IntPtr handle,byte[] packed,UIntPtr packedSize,byte[] data,UIntPtr size,IntPtr written);
  [DllImport("cabinet.dll")]
  static extern bool CloseDecompressor(IntPtr handle);
  readonly BinaryReader reader;
  IntPtr handle;
  public Unpacker(Stream source){
   reader=new BinaryReader(source);
   if(!CreateDecompressor(Lzms,IntPtr.Zero,out handle))throw new System.ComponentModel.Win32Exception();
  }
  public byte[] Next(){
   if(reader.BaseStream.Position==reader.BaseStream.Length)return null;
   int packedSize=reader.ReadInt32(),size=reader.ReadInt32();
   if(size<=0 || size>LargestBlock || packedSize<=0 || packedSize>reader.BaseStream.Length)throw new InvalidDataException("The video engine is damaged.");
   var packed=reader.ReadBytes(packedSize);
   var data=new byte[size];
   if(!Decompress(handle,packed,(UIntPtr)packed.Length,data,(UIntPtr)size,IntPtr.Zero))throw new System.ComponentModel.Win32Exception();
   return data;
  }
  public void Dispose(){
   if(handle!=IntPtr.Zero)CloseDecompressor(handle);
   handle=IntPtr.Zero;
   reader.Dispose();
  }
 }

 sealed class LocalRenderer : IDisposable {
  readonly string folder;
  readonly CancellationToken token;
  public LocalRenderer(CancellationToken cancellation){
   token=cancellation;
   folder=Path.Combine(Path.GetTempPath(),"RareCut-"+Guid.NewGuid().ToString("N"));
   Directory.CreateDirectory(folder);
   try{
    ExtractEngine();
   }catch{Dispose();throw;}
  }

  void ExtractEngine(){
   // Unpack block by block from the assembly into the Windows archive reader. Windows 10's tar.exe cannot read .xz.
   token.ThrowIfCancellationRequested();
   var info=new System.Diagnostics.ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"tar.exe"),"-xf -"){
    UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=folder,
    RedirectStandardInput=true,RedirectStandardError=true
   };
   using(var resource=typeof(RareCut).Assembly.GetManifestResourceStream("engine.tar.lzms"))
   using(var unpacker=new Unpacker(resource))
   using(var extractor=System.Diagnostics.Process.Start(info)){
    var errors=extractor.StandardError.ReadToEndAsync();
    try{
     using(var input=extractor.StandardInput.BaseStream){
      byte[] block;
      while((block=unpacker.Next())!=null){
       token.ThrowIfCancellationRequested();
       input.Write(block,0,block.Length);
      }
     }
    }finally{
     extractor.WaitForExit();
    }
    token.ThrowIfCancellationRequested();
    if(extractor.ExitCode!=0)throw new IOException("Video engine extraction failed · "+errors.Result.Trim());
   }
  }

  public void Dispose(){
   try{Directory.Delete(folder,true);}
   catch(IOException){}
   catch(UnauthorizedAccessException){}
  }
  static string Number(double n){return n.ToString("0.########",System.Globalization.CultureInfo.InvariantCulture);}
  static string Quote(string s){return "\""+s+"\"";}

  void Run(string program,string arguments,Action pulse){
   token.ThrowIfCancellationRequested();
   var info=new System.Diagnostics.ProcessStartInfo(Path.Combine(folder,program),arguments){
    UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=folder,RedirectStandardError=true
   };
   using(var process=System.Diagnostics.Process.Start(info)){
    var errors=process.StandardError.ReadToEndAsync();
    while(!process.WaitForExit(160)){
     if(token.IsCancellationRequested){
      try{process.Kill();}catch(InvalidOperationException){}
      process.WaitForExit();
      token.ThrowIfCancellationRequested();
     }
     if(pulse!=null)pulse();
    }
    token.ThrowIfCancellationRequested();
    if(process.ExitCode!=0){
     var error=errors.Result.Trim();
     if(error.Length>350)error=error.Substring(error.Length-350);
     throw new IOException(program+" · "+error);
    }
   }
  }

  public void CheckFiles(){
   foreach(string file in new[]{"ffmpeg.exe","rife-ncnn-vulkan.exe","vcomp140.dll",@"rife-v4.6\flownet.bin"})
    if(!File.Exists(Path.Combine(folder,file)))throw new IOException("Missing from the video engine: "+file);
   FF("-f lavfi -i testsrc=duration=0.2 -f null -");
  }
  void FF(string args){
   Run("ffmpeg.exe","-nostdin -hide_banner -loglevel error -y "+args,null);
  }
  const string Encode=" -c:v h264_nvenc -preset p5 -rc vbr -cq 16 -b:v 0 -pix_fmt yuv420p ";
  const string Audio=" -c:a aac -b:a 192k -movflags +faststart ";

  public string Render(string input,string destination,double start,double end,int rate,bool ai,
                       double source,uint width,uint height,IProgress<double> progress){
   var temp=Path.Combine(Path.GetDirectoryName(destination),".rarecut-"+Guid.NewGuid().ToString("N")+".mp4");
   string seek="-ss "+Number(start)+" -t "+Number(end-start)+" -i "+Quote(input);
   string scale="scale="+width+":"+height+":flags=lanczos,setsar=1";
   try{
    if(ai){
     int frames=Math.Max(1,(int)Math.Round((end-start)*rate));
     RenderBatches(input,start,end,frames,rate,source,scale,progress);
     FF("-f concat -safe 1 -i parts.txt "+seek+" -map 0:v:0 -map 1:a? -c:v copy "+Audio+" -t "+Number(end-start)+" "+Quote(temp));
    }else{
     FF(seek+" -map 0:v:0 -map 0:a? -vf fps="+rate+","+scale+Encode+Audio+Quote(temp));
    }
    token.ThrowIfCancellationRequested();
    return PublishClip(temp,destination);
   }finally{if(File.Exists(temp))File.Delete(temp);}
  }

  void RenderBatches(string input,double start,double end,int frames,int rate,double source,
                     string scale,IProgress<double> progress){
   int baseRate=Math.Max(1,(int)Math.Round(source));
   string incoming=Path.Combine(folder,"incoming");
   string generated=Path.Combine(folder,"generated");
   var parts=new List<string>();
   // One look-ahead frame keeps motion continuous between bounded batches.
   for(int first=0;first<frames;first+=rate*2){
    token.ThrowIfCancellationRequested();
    int count=Math.Min(rate*2,frames-first);
    double at=start+(double)first/rate;
    int needed=(int)Math.Ceiling((double)count*baseRate/rate)+1;
    Directory.CreateDirectory(incoming);
    Directory.CreateDirectory(generated);
    FF("-ss "+Number(at)+" -t "+Number(end-at)+" -i "+Quote(input)+
       " -an -vf fps="+baseRate+":round=up,"+scale+" -frames:v "+needed+" -compression_level 1 incoming/%08d.png");
    int available=Directory.GetFiles(incoming,"*.png").Length;
    if(available==0)throw new IOException("No decodable frame at "+Number(at)+" s.");
    int produced=Math.Max(count,(int)Math.Round((double)available*rate/baseRate));
    if(available==1){
     for(int n=1;n<=count;n++)File.Copy(Path.Combine(incoming,"00000001.png"),Path.Combine(generated,n.ToString("D8")+".png"));
    }else{
     Run("rife-ncnn-vulkan.exe","-i incoming -o generated -m rife-v4.6 -n "+produced+" -f %08d.png -j 2:2:2",delegate{
      int ready=Directory.GetFiles(generated,"*.png").Length;
      progress.Report(96.0*(first+count*Math.Min(1.0,(double)ready/produced))/frames);
     });
    }
    if(Directory.GetFiles(generated,"*.png").Length<count)throw new IOException("Incomplete RIFE interpolation.");
    string part="part"+parts.Count+".mp4";
    FF("-framerate "+rate+" -start_number 1 -i generated/%08d.png -frames:v "+count+Encode+" -video_track_timescale 90000 "+part);
    parts.Add("file "+part);
    Directory.Delete(incoming,true);
    Directory.Delete(generated,true);
    progress.Report(96.0*(first+count)/frames);
   }
   File.WriteAllLines(Path.Combine(folder,"parts.txt"),parts);
  }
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
   var settings=MediaEncodingProfile.CreateMp4(VideoEncodingQuality.HD1080p).Video;
   ConfigureVideo(clip.GetVideoEncodingProperties(),settings,resolution);
   uint width=settings.Width,height=settings.Height;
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
     saved=await Task.Run(()=>renderer.Render(path,output,start,end,fps,interpolate,source,width,height,progress));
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
 const string Layout=@"<Window xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' Title='Rare Cutter' Width='970' Height='720' MinWidth='760' MinHeight='500' Background='Black' Foreground='White' FontFamily='"+UiFont+@"' UseLayoutRounding='True' SnapsToDevicePixels='True' WindowStartupLocation='CenterScreen'>
 <Window.Resources>
  <Style TargetType='Button'>
   <Setter Property='Cursor' Value='Hand'/>
   <Setter Property='Margin' Value='0,0,8,0'/>
   <Setter Property='Padding' Value='14,0'/>
   <Setter Property='Height' Value='31'/>
   <Setter Property='FontSize' Value='13'/>
   <Setter Property='Background' Value='#151515'/>
   <Setter Property='Foreground' Value='White'/>
   <Setter Property='FontWeight' Value='Bold'/>
   <Setter Property='Template'><Setter.Value>
    <ControlTemplate TargetType='Button'>
     <Border CornerRadius='16' Background='{TemplateBinding Background}' BorderBrush='#2A2A2A' BorderThickness='1' Padding='{TemplateBinding Padding}'>
      <ContentPresenter VerticalAlignment='Center' HorizontalAlignment='Center'/>
     </Border>
     <ControlTemplate.Triggers>
      <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='.35'/><Setter Property='Cursor' Value='Arrow'/></Trigger>
     </ControlTemplate.Triggers>
    </ControlTemplate>
   </Setter.Value></Setter>
  </Style>
  <Style x:Key='CaptionButton' TargetType='Button'>
   <Setter Property='Width' Value='46'/>
   <Setter Property='Height' Value='60'/>
   <Setter Property='VerticalAlignment' Value='Top'/>
   <Setter Property='Margin' Value='0,1,0,0'/>
   <Setter Property='Cursor' Value='Arrow'/>
   <Setter Property='FontFamily' Value='Segoe MDL2 Assets'/>
   <Setter Property='FontSize' Value='10'/>
   <Setter Property='Foreground' Value='White'/>
   <Setter Property='Template'><Setter.Value>
    <ControlTemplate TargetType='Button'>
     <Border x:Name='HitArea' Background='Transparent'>
      <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
     </Border>
     <ControlTemplate.Triggers>
      <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='HitArea' Property='Background' Value='#191919'/></Trigger>
      <Trigger Property='IsPressed' Value='True'><Setter TargetName='HitArea' Property='Background' Value='#252525'/></Trigger>
      <MultiTrigger>
       <MultiTrigger.Conditions><Condition Property='IsMouseOver' Value='True'/><Condition Property='Tag' Value='Close'/></MultiTrigger.Conditions>
       <Setter TargetName='HitArea' Property='Background' Value='#C42B1C'/>
      </MultiTrigger>
      <MultiTrigger>
       <MultiTrigger.Conditions><Condition Property='IsPressed' Value='True'/><Condition Property='Tag' Value='Close'/></MultiTrigger.Conditions>
       <Setter TargetName='HitArea' Property='Background' Value='#9F2218'/>
      </MultiTrigger>
     </ControlTemplate.Triggers>
    </ControlTemplate>
   </Setter.Value></Setter>
  </Style>
 </Window.Resources>
 <Border x:Name='WindowFrame' CornerRadius='8' BorderBrush='#292929' BorderThickness='1' Background='Black'>
 <Grid Margin='21,0,21,19'><Grid.RowDefinitions><RowDefinition Height='71'/><RowDefinition Height='*'/><RowDefinition Height='Auto'/><RowDefinition Height='Auto'/></Grid.RowDefinitions>
 <DockPanel Margin='0,0,-21,0'>
  <StackPanel x:Name='WindowTools' DockPanel.Dock='Right' Orientation='Horizontal'>
   <StackPanel x:Name='Actions' Orientation='Horizontal' Margin='0,0,4,0' VerticalAlignment='Center'>
   <Button x:Name='Explorer'/>
   <Button x:Name='Replay' ToolTip='NVIDIA Replay · Settings → Video capture' Content='NVIDIA Replay'/>
   <Button x:Name='Open' Content='Open clip' Visibility='Collapsed'/>
   </StackPanel>
   <Button x:Name='Minimize' Style='{StaticResource CaptionButton}' Content='&#xE921;' ToolTip='Minimize' AutomationProperties.Name='Minimize'/>
   <Button x:Name='Maximize' Style='{StaticResource CaptionButton}' Content='&#xE922;' ToolTip='Maximize' AutomationProperties.Name='Maximize or restore'/>
   <Button x:Name='CloseWindow' Style='{StaticResource CaptionButton}' Content='&#xE8BB;' ToolTip='Close' AutomationProperties.Name='Close' Tag='Close'/>
  </StackPanel>
  <StackPanel x:Name='Brand' Orientation='Horizontal' VerticalAlignment='Center'>
   <Ellipse Width='9' Height='9' Fill='White' Margin='0,0,9,0' VerticalAlignment='Center'>
    <Ellipse.Effect><DropShadowEffect Color='White' ShadowDepth='0' BlurRadius='12' Opacity='.65'/></Ellipse.Effect>
   </Ellipse>
   <TextBlock Text='Rare Cutter' VerticalAlignment='Center' FontWeight='Bold' FontSize='15'/>
   <ToggleButton x:Name='Info' Width='22' Height='22' Margin='20,0,0,0' Cursor='Hand'
                 ToolTip='About Rare Cutter' AutomationProperties.Name='About Rare Cutter'>
    <ToggleButton.Template>
     <ControlTemplate TargetType='ToggleButton'>
      <Border x:Name='Circle' Background='#1A1A1A' CornerRadius='11'>
       <TextBlock x:Name='Letter' Text='I' Foreground='#BDBDBD' FontSize='11' FontWeight='Bold'
                  HorizontalAlignment='Center' VerticalAlignment='Center'/>
      </Border>
      <ControlTemplate.Triggers>
       <Trigger Property='IsMouseOver' Value='True'>
        <Setter TargetName='Circle' Property='Background' Value='White'/>
        <Setter TargetName='Letter' Property='Foreground' Value='Black'/>
       </Trigger>
       <Trigger Property='IsChecked' Value='True'>
        <Setter TargetName='Circle' Property='Background' Value='White'/>
        <Setter TargetName='Letter' Property='Foreground' Value='Black'/>
       </Trigger>
      </ControlTemplate.Triggers>
     </ControlTemplate>
    </ToggleButton.Template>
   </ToggleButton>
   <Popup x:Name='InfoPanel' Placement='Bottom' PlacementTarget='{Binding ElementName=Info}'
          HorizontalOffset='-108' VerticalOffset='1' AllowsTransparency='True' StaysOpen='False'
          IsOpen='{Binding IsChecked, ElementName=Info, Mode=TwoWay}'>
    <Border x:Name='InfoCard' Background='White' CornerRadius='16' Width='270' Padding='11,12,11,18' Margin='7'
            TextElement.Foreground='Black' TextElement.FontFamily='"+UiFont+@"' TextElement.FontSize='13'>
     <Border.Effect><DropShadowEffect BlurRadius='12' ShadowDepth='3' Opacity='.4'/></Border.Effect>
     <StackPanel>
      <DockPanel Margin='3,0,3,9'>
       <TextBlock x:Name='InfoVersion' DockPanel.Dock='Right' Foreground='#888' FontSize='12.5' VerticalAlignment='Center'/>
       <TextBlock Text='Rare Cutter' FontSize='14' FontWeight='Bold'/>
      </DockPanel>
      <Border Background='#F4F4F4' CornerRadius='14' Height='39' Padding='11,0' Margin='0,0,0,10'>
       <DockPanel VerticalAlignment='Center'>
        <TextBlock DockPanel.Dock='Right' Text='Soon' FontWeight='Bold' FontSize='19'/>
        <TextBlock Text='Active users' Foreground='#666' VerticalAlignment='Center'/>
       </DockPanel>
      </Border>
      <Grid>
       <Grid.Resources>
        <Style TargetType='Button'>
         <Setter Property='Cursor' Value='Hand'/>
         <Setter Property='FontSize' Value='12'/>
         <Setter Property='FontWeight' Value='Bold'/>
         <Setter Property='Height' Value='28'/>
         <Setter Property='Template'><Setter.Value>
          <ControlTemplate TargetType='Button'>
           <Border CornerRadius='14' Background='{TemplateBinding Background}'>
            <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
           </Border>
           <ControlTemplate.Triggers>
            <Trigger Property='IsMouseOver' Value='True'><Setter Property='Opacity' Value='.8'/></Trigger>
            <Trigger Property='IsPressed' Value='True'><Setter Property='Opacity' Value='.65'/></Trigger>
            <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='.45'/></Trigger>
           </ControlTemplate.Triggers>
          </ControlTemplate>
         </Setter.Value></Setter>
        </Style>
       </Grid.Resources>
       <Grid.ColumnDefinitions><ColumnDefinition Width='130'/><ColumnDefinition Width='8'/><ColumnDefinition/></Grid.ColumnDefinitions>
       <Button x:Name='CheckUpdates' Content='Check for updates' Background='Black' Foreground='White' ToolTip='Check GitHub for newer versions'/>
       <Button x:Name='Uninstall' Grid.Column='2' Content='Uninstall' Background='#EEE' Foreground='Black' ToolTip='Remove the Windows integration'/>
       <Button x:Name='CancelUpdate' Grid.Column='2' Content='Cancel' Visibility='Collapsed' Background='#EEE' Foreground='Black'/>
      </Grid>
      <TextBlock x:Name='InfoMessage' Margin='3,12,3,0' TextWrapping='Wrap' Foreground='#777' LineHeight='18'
                 Text='Video processing runs on your PC. Your clips stay on this device.'/>
     </StackPanel>
    </Border>
   </Popup>
  </StackPanel>
 </DockPanel>
 <Border x:Name='PreviewArea' Cursor='Hand' Grid.Row='1' Background='Black'>
  <Grid>
   <MediaElement x:Name='Video' Stretch='Uniform' LoadedBehavior='Manual' ScrubbingEnabled='True'/>
   <Border x:Name='VideoVeil' Opacity='0' IsHitTestVisible='False' Background='Black'/>
   <Popup x:Name='Feedback' Placement='Center' StaysOpen='True' AllowsTransparency='True'
          IsHitTestVisible='False' Focusable='False' PopupAnimation='None'>
    <Grid x:Name='PlaybackBadge' Width='48' Height='48' IsHitTestVisible='False'>
     <Path x:Name='PlayIcon' Opacity='0' Fill='White' Stroke='#65000000' StrokeThickness='1' Margin='4'
           Data='M12,8.5 Q12,5.7 14.6,7.2 L34,18.5 Q36.5,20 34,21.5 L14.6,32.8 Q12,34.3 12,31.5 Z'/>
     <Path x:Name='PauseIcon' Opacity='0' Fill='White' Stroke='#65000000' StrokeThickness='1' Margin='4'
           Data='M10,9.5 A2.8,2.8 0 0 1 15.6,9.5 V30.5 A2.8,2.8 0 0 1 10,30.5 Z M24.4,9.5 A2.8,2.8 0 0 1 30,9.5 V30.5 A2.8,2.8 0 0 1 24.4,30.5 Z'/>
    </Grid>
   </Popup>
   <Viewbox x:Name='EmptyState' HorizontalAlignment='Center' VerticalAlignment='Center' Margin='24,0' StretchDirection='DownOnly'>
    <StackPanel>
     <TextBlock x:Name='HomeTitle' FontSize='57' FontWeight='Bold' Text='Open a clip' TextAlignment='Center'/>
     <TextBlock x:Name='HomeHint' Foreground='#9A9A9A' FontSize='15' Margin='0,20,0,0' TextAlignment='Center'>Choose a video <Run Foreground='White' FontWeight='Bold'>or drop it here.</Run></TextBlock>
    </StackPanel>
   </Viewbox>
  </Grid>
 </Border>
 <StackPanel x:Name='Editor' Grid.Row='2' Margin='0,16,0,0'><DockPanel><TextBlock x:Name='Time' Typography.NumeralAlignment='Tabular' DockPanel.Dock='Right' Text='00:00.00' Foreground='#BDBDBD'/><TextBlock x:Name='NameLabel' Text='No clip loaded' TextTrimming='CharacterEllipsis' FontWeight='Bold'/></DockPanel><Canvas x:Name='Rail' Height='48' Margin='0,6' Background='Transparent' Cursor='Hand'>
  <Border Canvas.Top='14' Height='20' Width='{Binding ActualWidth, ElementName=Rail}' Background='#242424' CornerRadius='7'/>
  <Border x:Name='Selection' Canvas.Top='14' Height='20' Background='#BDBDBD'/>
  <Path x:Name='Waveform' Stroke='#88000000' StrokeThickness='1.6' StrokeStartLineCap='Round' StrokeEndLineCap='Round' IsHitTestVisible='False'/>
  <Path x:Name='Cuts' Stroke='Black' StrokeThickness='3' IsHitTestVisible='False'/>
  <Border x:Name='StartGrip' Canvas.Top='6' Width='20' Height='36' CornerRadius='7,2,2,7' Background='White' Cursor='SizeWE' ToolTip='Clip start'>
   <Border Width='3' Height='14' CornerRadius='1.5' Background='Black'/>
  </Border>
  <Border x:Name='EndGrip' Canvas.Top='6' Width='20' Height='36' CornerRadius='2,7,7,2' Background='White' Cursor='SizeWE' ToolTip='Clip end'>
   <Border Width='3' Height='14' CornerRadius='1.5' Background='Black'/>
  </Border>
  <Border x:Name='Cursor' Canvas.Top='2' Width='2' Height='44' Background='White' IsHitTestVisible='False'/>
 </Canvas>
 <DockPanel Margin='0,0,0,8'><TextBlock VerticalAlignment='Center' x:Name='Marks' Typography.NumeralAlignment='Tabular' Foreground='#BBBBBB' Margin='0'/></DockPanel><DockPanel><Button x:Name='Save' Content='Export MP4' Background='White' Foreground='Black' DockPanel.Dock='Right'/><Button x:Name='Fps' DockPanel.Dock='Right' ToolTip='Export frame rate and local AI interpolation'/><Button x:Name='Quality' DockPanel.Dock='Right' ToolTip='Export resolution and bitrate'/><StackPanel Orientation='Horizontal'><Button x:Name='Play' Width='78' Content='Play'/> <Border Background='#151515' BorderBrush='#2A2A2A' BorderThickness='1' CornerRadius='16' Height='31' Padding='0,0,9,0'>
  <StackPanel Orientation='Horizontal'>
   <Button x:Name='Mute' FontFamily='Segoe MDL2 Assets' FontSize='14' Width='29' Height='29' Margin='0,0,7,0' Padding='0' AutomationProperties.Name='Mute or unmute preview'/>
   <Slider x:Name='PreviewVolume' Minimum='0' Maximum='100' Value='50' Width='88' Height='27' Cursor='Hand'
           SmallChange='1' LargeChange='10' IsMoveToPointEnabled='True' IsSnapToTickEnabled='True' TickFrequency='1'
           ToolTip='Preview volume only' AutomationProperties.Name='Preview volume'>
    <Slider.Template>
     <ControlTemplate TargetType='Slider'>
      <Grid Background='Transparent'>
       <Track x:Name='PART_Track'>
        <Track.DecreaseRepeatButton>
         <RepeatButton Command='Slider.DecreaseLarge' Focusable='False'>
          <RepeatButton.Template><ControlTemplate TargetType='RepeatButton'>
           <Border Background='White' CornerRadius='2' Height='4'/>
          </ControlTemplate></RepeatButton.Template>
         </RepeatButton>
        </Track.DecreaseRepeatButton>
        <Track.Thumb>
         <Thumb Width='12' Focusable='False'>
          <Thumb.Template><ControlTemplate TargetType='Thumb'>
           <Grid Background='Transparent'><Ellipse Height='12' Fill='White'/></Grid>
          </ControlTemplate></Thumb.Template>
         </Thumb>
        </Track.Thumb>
        <Track.IncreaseRepeatButton>
         <RepeatButton Command='Slider.IncreaseLarge' Focusable='False'>
          <RepeatButton.Template><ControlTemplate TargetType='RepeatButton'>
           <Border Background='#565656' CornerRadius='2' Height='4'/>
          </ControlTemplate></RepeatButton.Template>
         </RepeatButton>
        </Track.IncreaseRepeatButton>
       </Track>
      </Grid>
     </ControlTemplate>
    </Slider.Template>
   </Slider>
   <TextBlock x:Name='Percent' Width='40' TextAlignment='Right' FontSize='12' Typography.NumeralAlignment='Tabular' VerticalAlignment='Center'/>
  </StackPanel>
 </Border></StackPanel></DockPanel>
 <DockPanel x:Name='ProgressRow' Visibility='Collapsed' Margin='0,10,0,0'>
  <Button DockPanel.Dock='Right' x:Name='CancelExport' Content='Cancel' Margin='10,0,8,0'/>
  <ProgressBar x:Name='Progress' Height='5' Foreground='White' Background='#303030' BorderThickness='0' Maximum='100'/>
 </DockPanel>
 </StackPanel><TextBlock Grid.Row='3' x:Name='Status' Foreground='#9A9A9A' TextWrapping='Wrap' Margin='0,12,0,0'/></Grid></Border></Window>";
}




























// Read the first audio stream as PCM without decoding video or writing a sidecar.
static class Waveform {
 const int Audio=-3, AllStreams=-2;
 [DllImport("mfplat.dll")] static extern int MFStartup(int version,int flags);
 [DllImport("mfplat.dll")] static extern int MFShutdown();
 [DllImport("mfplat.dll")] static extern int MFCreateMediaType(out IntPtr type);
 [DllImport("mfreadwrite.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
 static extern int MFCreateSourceReaderFromURL(string path,IntPtr attributes,out IntPtr reader);
 delegate int SelectStream(IntPtr reader,int stream,int selected);
 delegate int SetType(IntPtr reader,int stream,IntPtr reserved,IntPtr type);
 delegate int SetGuid(IntPtr type,ref Guid key,ref Guid value);
 delegate int SetInteger(IntPtr type,ref Guid key,int value);
 delegate int ReadSample(IntPtr reader,int stream,int flags,out int index,out int status,out long stamp,out IntPtr sample);
 delegate int GetBuffer(IntPtr sample,out IntPtr buffer);
 delegate int LockBuffer(IntPtr buffer,out IntPtr bytes,out int capacity,out int length);
 delegate int UnlockBuffer(IntPtr buffer);
 delegate int GetDuration(IntPtr sample,out long duration);

 static T Method<T>(IntPtr instance,int slot) where T:class{
  IntPtr table=Marshal.ReadIntPtr(instance);
  return (T)(object)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(table,slot*IntPtr.Size),typeof(T));
 }
 static void Check(int result){if(result<0)Marshal.ThrowExceptionForHR(result);}
 static void Attribute(IntPtr type,string key,string value){
  var id=new Guid(key);
  var format=new Guid(value);
  Check(Method<SetGuid>(type,24)(type,ref id,ref format));
 }

 public static double[] Read(string file,double seconds,CancellationToken token){
  var levels=new double[4096];
  Check(MFStartup(0x20070,0));
  IntPtr reader=IntPtr.Zero,type=IntPtr.Zero;
  try{
   Check(MFCreateSourceReaderFromURL(file,IntPtr.Zero,out reader));
   // IMFSourceReader: disable video before selecting audio.
   var select=Method<SelectStream>(reader,4);
   Check(select(reader,AllStreams,0));
   if(select(reader,Audio,1)<0)return levels;
   Check(MFCreateMediaType(out type));
   Attribute(type,"48eba18e-f8c9-4687-bf11-0a74c9f96a8f","73647561-0000-0010-8000-00aa00389b71");
   Attribute(type,"f7e34c9a-42e8-4714-b74b-cb29d72c35e5","00000001-0000-0010-8000-00aa00389b71");
   var bits=new Guid("f2deb57f-40fa-4764-aa33-ed4f2d1ff669");
   Check(Method<SetInteger>(type,21)(type,ref bits,16));
   Check(Method<SetType>(reader,7)(reader,Audio,IntPtr.Zero,type));
   var read=Method<ReadSample>(reader,9);
   var samples=new short[16384];
   double binsPerTick=levels.Length/(seconds*TimeSpan.TicksPerSecond);
   while(true){
    token.ThrowIfCancellationRequested();
    int index,status;
    long stamp;
    IntPtr sample;
    Check(read(reader,Audio,0,out index,out status,out stamp,out sample));
    if(sample!=IntPtr.Zero){
     try{
      long length;
      if(Method<GetDuration>(sample,37)(sample,out length)<0)length=0;
      IntPtr buffer;
      Check(Method<GetBuffer>(sample,41)(sample,out buffer));
      try{
       IntPtr data;
       int capacity,bytes;
       Check(Method<LockBuffer>(buffer,3)(buffer,out data,out capacity,out bytes));
       try{
        int count=bytes/2;
        if(samples.Length<count)samples=new short[count];
        Marshal.Copy(data,samples,0,count);
        double first=stamp*binsPerTick;
        double step=length*binsPerTick/Math.Max(1,count);
        for(int i=0;i<count;i++){
         int bin=(int)(first+i*step);
         if(bin<0 || bin>=levels.Length)continue;
         levels[bin]=Math.Max(levels[bin],Math.Abs((int)samples[i])/32768.0);
        }
       }finally{Method<UnlockBuffer>(buffer,4)(buffer);}
      }finally{Marshal.Release(buffer);}
     }finally{Marshal.Release(sample);}
    }
    if((status&2)!=0)break;
    if((status&1)!=0)throw new IOException("Audio could not be decoded");
   }
   return levels;
  }finally{
   if(type!=IntPtr.Zero)Marshal.Release(type);
   if(reader!=IntPtr.Zero)Marshal.Release(reader);
   MFShutdown();
  }
 }
}







