using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using Windows.Media.Editing;
using Windows.Media.MediaProperties;
using Windows.Media.Transcoding;
using Windows.Storage;

partial class RareCut {
 static void RunTests(){
  try{
   var ui=new RareCut();
   ui.Init();
   ui.TestTimeline();
   ui.TestKeys();
   TestUpdates();
   SynchronizationContext.SetSynchronizationContext(null);
   Test().GetAwaiter().GetResult();
  }catch(Exception e){
   File.WriteAllText("work/test-error.txt",e.ToString());
   Environment.ExitCode=1;
  }
 }
 void TestKeys(){
  left=0;right=60;
  var source=System.Windows.Interop.HwndSource.FromHwnd(new System.Windows.Interop.WindowInteropHelper(w).Handle);
  Func<Key,double,bool> press=(key,at)=>{
   position=at;
   var e=new KeyEventArgs(Keyboard.PrimaryDevice,source,Environment.TickCount,key){RoutedEvent=Keyboard.PreviewKeyDownEvent};
   w.RaiseEvent(e);
   return e.Handled;
  };
  if(!press(Key.I,20) || !press(Key.O,40) || left!=20 || right!=40)throw new Exception("I and O keys");
  if(press(Key.A,30) || left!=20 || right!=40)throw new Exception("Unused key");
 }
 static void TestUpdates(){
  var current=new Version(1,0,0,0);
  Func<string,string,string,Release> read=(tag,file,digest)=>NewerRelease(
   "{\"tag_name\":\""+tag+"\",\"assets\":[{\"name\":\""+file+"\",\"size\":5,\"digest\":\""+digest+"\"}]}",current);
  string sha="sha256:"+new string('a',64);
  if(read("v1.0","RareCut-Setup-v1.0.exe",sha)!=null)throw new Exception("1.0 offered to 1.0");
  foreach(string version in new[]{"1.1","1.10","2.0"})
   if(read("v"+version,"RareCut-Setup-v"+version+".exe",sha).Installer.name!="RareCut-Setup-v"+version+".exe")throw new Exception("Update to "+version);
  foreach(var bad in new[]{new[]{"v1.1","Other.exe",sha},new[]{"v1.1","RareCut-Setup-v1.1.exe","sha256:short"},new[]{"1.1","RareCut-Setup-v1.1.exe",sha}}){
   bool refused=false;
   try{read(bad[0],bad[1],bad[2]);}catch(InvalidDataException){refused=true;}
   if(!refused)throw new Exception("Accepted "+String.Join(" ",bad));
  }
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
  var fixture=Path.GetFullPath("work/test-source.mp4");
  using(File.Create(fixture)){}
  var media=new MediaComposition();
  media.Clips.Add(MediaClip.CreateFromColor(Windows.UI.Colors.Gray,TimeSpan.FromSeconds(3)));
  await AddTestAudio(media);
  var result=await media.RenderToFileAsync(await StorageFile.GetFileFromPathAsync(fixture).Resolve<StorageFile>(),MediaTrimmingPreference.Precise,MediaEncodingProfile.CreateMp4(VideoEncodingQuality.HD720p)).Resolve(null);
  if(result!=TranscodeFailureReason.None)throw new Exception(result.ToString());
  var loaded=await MediaClip.CreateFromFileAsync(await StorageFile.GetFileFromPathAsync(fixture).Resolve<StorageFile>()).Resolve<MediaClip>();
  var bins=Waveform.Read(fixture,3,CancellationToken.None);
  if(bins[600]>.01 || bins[2000]<.01 || bins[2000]>.25 || bins[3500]<.45)throw new Exception("Audio levels: "+bins[600]+", "+bins[2000]+", "+bins[3500]);
  var videos=Path.GetFullPath("work/Videos-"+Guid.NewGuid());
  var destination=ExportDestination(videos,fixture);
  foreach(int target in new int[]{0,720,480}){
   var path=await Export(loaded,0.5,2,destination,target,null,CancellationToken.None);
   if(target==480 && !path.EndsWith(" (3).mp4"))throw new Exception(path);
   var read=await MediaClip.CreateFromFileAsync(await StorageFile.GetFileFromPathAsync(path).Resolve<StorageFile>()).Resolve<MediaClip>();
   var actual=read.GetVideoEncodingProperties();
   if(actual.Height!=(target==480 ? 480 : 720) || actual.Width!=(target==480 ? 854 : 1280))throw new Exception(actual.Width+"x"+actual.Height);
   if(Math.Abs(read.OriginalDuration.TotalSeconds-1.5)>.11) throw new Exception("Exported duration "+read.OriginalDuration);
  }
 }

 static void Screenshot(Visual element,int width,int height,string file){
  var image=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
  image.Render(element);
  var png=new PngBitmapEncoder();
  png.Frames.Add(BitmapFrame.Create(image));
  using(var stream=File.Create(file))png.Save(stream);
 }
 void TestTimeline(){
  new System.Windows.Interop.WindowInteropHelper(w).EnsureHandle();
  var menu=OptionsMenu(quality,"Export quality");
  menu.Items.Add(new MenuItem{Header="Source",Tag="1920 × 1080",IsChecked=true});
  menu.Items.Add(new MenuItem{Header="720p",Tag="1280 × 720"});
  menu.Measure(new System.Windows.Size(300,300));
  menu.Arrange(new System.Windows.Rect(0,0,menu.DesiredSize.Width,menu.DesiredSize.Height));
  menu.UpdateLayout();
  Screenshot(menu,270,150,"work/quality.png");
  var root=(FrameworkElement)w.Content;
  root.Measure(new System.Windows.Size(970,720));
  root.Arrange(new System.Windows.Rect(0,0,970,720));
  root.UpdateLayout();
  Screenshot(root,970,720,"work/home.png");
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
  Screenshot(root,760,500,"work/editor.png");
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
}
