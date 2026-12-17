param(
 [Parameter(Mandatory=$true)][string]$Zig,
 [Parameter(Mandatory=$true)][string]$MakeAppx
)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$Zig=(Resolve-Path -LiteralPath $Zig).Path
$MakeAppx=(Resolve-Path -LiteralPath $MakeAppx).Path
$env:ZIG_GLOBAL_CACHE_DIR=Join-Path $PSScriptRoot 'work/zig-global'
$env:ZIG_LOCAL_CACHE_DIR=Join-Path $PSScriptRoot 'work/zig-local'
New-Item -ItemType Directory -Force work/menu/Assets | Out-Null
Copy-Item src/windows/AppxManifest.xml work/menu/
Copy-Item src/windows/Assets/*.png work/menu/Assets/
Copy-Item design/RareCutter.ico work/menu/Assets/
& $Zig c++ -target x86_64-windows-gnu -O2 -s -shared src/windows/CutterMenu.cpp -o work/menu/CutterMenu.dll -lole32 -lshlwapi -lshell32 -ladvapi32 -luuid
if($LASTEXITCODE -ne 0){throw 'The Explorer DLL failed to build.'}
& $Zig c++ -target x86_64-windows-gnu -O2 -s -mwindows src/windows/CutterMenu.cpp -o work/menu/CutterLauncher.exe -lole32 -lshlwapi -lshell32 -ladvapi32 -luuid
if($LASTEXITCODE -ne 0){throw 'The launcher failed to build.'}
$files=@('AppxManifest.xml','CutterMenu.dll','CutterLauncher.exe','Assets\Large.png','Assets\Small.png','Assets\Store.png','Assets\RareCutter.ico')
@('[Files]')+@($files | ForEach-Object {'"work/menu/'+$_+'" "'+$_+'"'}) | Set-Content work/menu.map
& $MakeAppx pack /f work/menu.map /p dependencies/CutterMenu.msix /o
exit $LASTEXITCODE
