using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Windows.Foundation;
using Windows.Media.Ocr;

partial class RareCut {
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
}
