using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Controls;
using Microsoft.Win32;

partial class RareCut {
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
}
