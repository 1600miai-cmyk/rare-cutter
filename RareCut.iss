#define AppVersion GetVersionNumbersString("bin\RareCut.exe")
[Setup]
AppId=RareCut.Desktop
AppName=Rare Cut
AppVersion={#AppVersion}
AppPublisher=Rare Cut
AppPublisherURL=https://github.com/1600miai-cmyk/rare-cutter
DefaultDirName={localappdata}\Programs\RareCut\app
DisableDirPage=yes
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.22000
WizardStyle=modern
SetupIconFile=design\RareCutter.ico
UninstallDisplayIcon={app}\RareCut.exe
OutputDir=bin
OutputBaseFilename=RareCut-Setup-v{#Copy(AppVersion,1,Len(AppVersion)-4)}
Compression=lzma2/max
CloseApplicationsFilter=RareCut.exe

[Files]
Source: "bin\RareCut.exe"; DestDir: "{app}"; Flags: ignoreversion nocompression
Source: "dependencies\*-LICENSE.txt"; DestDir: "{app}\licenses"; Flags: ignoreversion

[Icons]
Name: "{userprograms}\Rare Cut"; Filename: "{app}\RareCut.exe"

[Run]
Filename: "{app}\RareCut.exe"; Parameters: "--refresh-integration"; Flags: runhidden waituntilterminated
Filename: "{app}\RareCut.exe"; Description: "Launch Rare Cut"; Flags: postinstall nowait skipifsilent

[UninstallRun]
Filename: "{app}\RareCut.exe"; Parameters: "--remove-integration"; Flags: runhidden waituntilterminated; RunOnceId: "RemoveExplorer"
