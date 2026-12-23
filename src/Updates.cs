using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Shell;

partial class RareCut {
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
  using(var reader=new StreamReader(response.GetResponseStream()))return NewerRelease(reader.ReadToEnd(),AppVersion);
 }

 // Null when this release is not newer than the current version.
 static Release NewerRelease(string json,Version current){
  var release=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Release>(json);
  Version version;
  if(release==null || String.IsNullOrEmpty(release.tag_name) ||
     !Version.TryParse(release.tag_name.TrimStart('v'),out version) || release.tag_name!="v"+version)
   throw new InvalidDataException("Unknown release version.");
  release.Version=version;
  if(version<=current)return null;
  string name="RareCut-Setup-v"+version+".exe";
  var asset=Array.Find(release.assets ?? new ReleaseAsset[0],a=>a.name==name);
  if(asset==null || asset.size<=0 || asset.size>512L*1024*1024 || asset.digest==null ||
     !System.Text.RegularExpressions.Regex.IsMatch(asset.digest,@"\Asha256:[0-9a-f]{64}\z"))
   throw new InvalidDataException("No verifiable installer for this release.");
  release.Installer=asset;
  return release;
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
}
