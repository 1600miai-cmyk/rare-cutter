#define AppVersion GetVersionNumbersString("bin\RareCut.exe")
[Setup]
AppId=RareCut.Desktop
AppName=Rare Cutter
AppVersion={#AppVersion}
AppPublisher=Rare Cutter
AppPublisherURL=https://github.com/1600miai-cmyk/rare-cutter
DefaultDirName={localappdata}\Programs\RareCut\app
DisableDirPage=yes
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
WizardStyle=modern
SetupIconFile=design\RareCutter.ico
UninstallDisplayName=Rare Cutter
UninstallDisplayIcon={app}\RareCut.exe
OutputDir=bin
OutputBaseFilename=RareCut-Setup-v{#Copy(AppVersion,1,Len(AppVersion)-4)}
Compression=lzma2/max
CloseApplicationsFilter=RareCut.exe

[Files]
Source: "design\RareCutter.ico"; DestDir: "{app}"; Flags: ignoreversion
Source: "bin\RareCut.exe"; DestDir: "{app}"; Flags: ignoreversion nocompression
Source: "dependencies\*-LICENSE.txt"; DestDir: "{app}\licenses"; Flags: ignoreversion

[InstallDelete]
Type: files; Name: "{userprograms}\Rare Cut.lnk"

[Icons]
Name: "{userprograms}\Rare Cutter"; Filename: "{app}\RareCut.exe"; IconFilename: "{app}\RareCutter.ico"
Name: "{userdesktop}\Rare Cutter"; Filename: "{app}\RareCut.exe"; IconFilename: "{app}\RareCutter.ico"; Check: FirstInstall

[Run]
Filename: "{app}\RareCut.exe"; Parameters: "--refresh-integration"; Flags: runhidden waituntilterminated
Filename: "{app}\RareCut.exe"; Description: "Launch Rare Cutter"; Flags: postinstall nowait skipifsilent

Filename: "{app}\RareCut.exe"; Parameters: "--updated ""{code:SetupFile}"""; WorkingDir: "{app}"; Flags: nowait skipifnotsilent; Check: FromApp

[UninstallRun]
Filename: "{app}\RareCut.exe"; Parameters: "--remove-integration"; Flags: runhidden waituntilterminated; RunOnceId: "RemoveExplorer"

[Code]
var
  UpdateComplete, AlreadyThere, StillOpen: Boolean;

// The shared window of the Rare apps starts this installer from a temporary copy and gives the real path.
function SetupFile(Param: String): String;
begin
  Result := GetEnv('RARE_SETUP');
  if Result = '' then Result := ExpandConstant('{srcexe}');
end;

// An update must not bring back a desktop shortcut the user deleted.
function InitializeSetup: Boolean;
begin
  AlreadyThere := FileExists(ExpandConstant('{localappdata}\Programs\RareCut\app\RareCut.exe'));
  Result := True;
end;

function FirstInstall: Boolean;
begin
  Result := not AlreadyThere;
end;

function FromApp: Boolean;
begin
  Result := WizardSilent and (ExpandConstant('{param:FROMAPP|0}') = '1');
end;

function OpenProcess(Access: LongWord; Inherit: Boolean; Pid: LongWord): THandle;
  external 'OpenProcess@kernel32.dll stdcall';
function WaitForSingleObject(Handle: THandle; Milliseconds: LongWord): LongWord;
  external 'WaitForSingleObject@kernel32.dll stdcall';
function CloseHandle(Handle: THandle): Boolean;
  external 'CloseHandle@kernel32.dll stdcall';

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Parent: THandle;
  Pid: Integer;
begin
  Result := '';
  if not FromApp then Exit;
  Pid := StrToIntDef(ExpandConstant('{param:RARECUTPID|0}'), 0);
  if Pid <= 0 then Exit;
  Parent := OpenProcess($00100000, False, Pid);
  if Parent <> 0 then
  begin
    try
      StillOpen := WaitForSingleObject(Parent, 30000) <> 0;
      if StillOpen then Result := 'Rare Cutter is still running.';
    finally
      CloseHandle(Parent);
    end;
  end;
end;

procedure CurStepChanged(Step: TSetupStep);
begin
  if Step = ssDone then UpdateComplete := True;
end;

procedure DeinitializeSetup;
var
  App: String;
  Code: Integer;
begin
  if FromApp and not UpdateComplete then
  begin
    MsgBox('Rare Cutter could not finish updating. Close all Rare Cutter windows and try again.', mbError, MB_OK);
    App := ExpandConstant('{localappdata}\Programs\RareCut\app\RareCut.exe');
    if FileExists(App) and not StillOpen then Exec(App, '', '', SW_SHOW, ewNoWait, Code);
  end;
end;
