Set-Location -LiteralPath $PSScriptRoot
$ErrorActionPreference='Stop'
New-Item -ItemType Directory -Force -Path bin,work | Out-Null
$engine=(Get-FileHash -LiteralPath dependencies/engine.zip).Hash
$archive="work/engine-$engine.tar.lzms"
if(!(Test-Path -LiteralPath $archive)){
 $stage=New-Item -ItemType Directory -Path ("work/pack-"+[guid]::NewGuid().ToString('N'))
 try{
  Add-Type -AssemblyName System.IO.Compression.FileSystem
  [IO.Compression.ZipFile]::ExtractToDirectory((Resolve-Path dependencies/engine.zip).Path,$stage.FullName)
  $tar=$stage.FullName+'.tar'
  $packed=$tar+'.lzms'
  & "$env:WINDIR/System32/tar.exe" -cf $tar -C $stage.FullName ffmpeg.exe LICENSE LICENSE.txt rife-ncnn-vulkan.exe vcomp140.dll rife-v4.6
  if($LASTEXITCODE){throw 'Video engine compression failed.'}
  & ./tools/pack-engine.ps1 $tar $packed
  Move-Item -LiteralPath $packed -Destination $archive
 }finally{
  if($stage.Parent.FullName -eq (Resolve-Path work).Path){
   Remove-Item -LiteralPath $stage.FullName -Recurse -Force
   if(Test-Path -LiteralPath "$($stage.FullName).tar"){Remove-Item -LiteralPath "$($stage.FullName).tar"}
  }
 }
}
$f = "$env:WINDIR/Microsoft.NET/Framework64/v4.0.30319"
$refs = @("$f/System.Drawing.dll","$f/WPF/UIAutomationClient.dll","$f/WPF/UIAutomationTypes.dll","$f/System.Windows.Forms.dll","$f/WPF/WindowsBase.dll","$f/WPF/PresentationCore.dll","$f/WPF/PresentationFramework.dll","$f/System.Xaml.dll","$f/System.Runtime.WindowsRuntime.dll","$env:WINDIR/Microsoft.NET/assembly/GAC_MSIL/System.Runtime/v4.0_4.0.0.0__b03f5f7f11d50a3a/System.Runtime.dll","$f/Facades/System.Runtime.InteropServices.WindowsRuntime.dll")
$refs += "$f/System.Web.Extensions.dll"
$refs += Get-ChildItem "$env:WINDIR/System32/WinMetadata/Windows.*.winmd" | ForEach-Object FullName
& "$f/csc.exe" /nologo /optimize+ /win32icon:design\RareCutter.ico /resource:dependencies\CutterMenu.msix,CutterMenu.msix "/resource:$archive,engine.tar.lzms" /target:winexe /platform:x64 /out:bin\RareCut.exe ($refs | Where-Object {Test-Path $_} | ForEach-Object {"/r:$_"}) src\RareCut.cs
exit $LASTEXITCODE
