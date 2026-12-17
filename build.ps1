Set-Location -LiteralPath $PSScriptRoot
New-Item -ItemType Directory -Force -Path bin,work | Out-Null
$f = "$env:WINDIR/Microsoft.NET/Framework64/v4.0.30319"
$refs = @("$f/System.Drawing.dll","$f/WPF/UIAutomationClient.dll","$f/WPF/UIAutomationTypes.dll","$f/System.Windows.Forms.dll","$f/WPF/WindowsBase.dll","$f/WPF/PresentationCore.dll","$f/WPF/PresentationFramework.dll","$f/System.Xaml.dll","$f/System.Runtime.WindowsRuntime.dll","$env:WINDIR/Microsoft.NET/assembly/GAC_MSIL/System.Runtime/v4.0_4.0.0.0__b03f5f7f11d50a3a/System.Runtime.dll","$f/Facades/System.Runtime.InteropServices.WindowsRuntime.dll")
$refs += "$f/System.Web.Extensions.dll"
$refs += Get-ChildItem "$env:WINDIR/System32/WinMetadata/Windows.*.winmd" | ForEach-Object FullName
& "$f/csc.exe" /nologo /win32icon:design\RareCutter.ico /resource:dependencies\CutterMenu.msix,CutterMenu.msix /resource:dependencies\engine.zip,engine.zip /r:System.IO.Compression.dll /target:winexe /platform:x64 /out:bin\RareCut.exe ($refs | Where-Object {Test-Path $_} | ForEach-Object {"/r:$_"}) src\RareCut.cs
exit $LASTEXITCODE
