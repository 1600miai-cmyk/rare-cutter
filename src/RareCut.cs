using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Shell;
using Microsoft.Win32;
using Windows.Foundation;
using Windows.Media.Editing;
using Windows.Storage;

[assembly: System.Reflection.AssemblyVersion("21.20.0.0")]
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
partial class RareCut {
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

 string startupFile;
 void LoadArgument(object sender,EventArgs e){
  w.ContentRendered-=LoadArgument;
  if(File.Exists(startupFile))Load(Path.GetFullPath(startupFile));
  else{
   if(Find<Viewbox>("EmptyState").Visibility!=Visibility.Visible)ShowHome();
   status.Text="Video not found · "+startupFile;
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
}
