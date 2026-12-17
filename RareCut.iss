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
Source: "design\RareCutter.ico"; DestDir: "{app}"; Flags: ignoreversion
Source: "bin\RareCut.exe"; DestDir: "{app}"; Flags: ignoreversion nocompression
Source: "dependencies\*-LICENSE.txt"; DestDir: "{app}\licenses"; Flags: ignoreversion

[Icons]
Name: "{userprograms}\Rare Cut"; Filename: "{app}\RareCut.exe"; IconFilename: "{app}\RareCutter.ico"

[Run]
Filename: "{app}\RareCut.exe"; Parameters: "--refresh-integration"; Flags: runhidden waituntilterminated
Filename: "{app}\RareCut.exe"; Description: "Launch Rare Cut"; Flags: postinstall nowait skipifsilent

Filename: "{app}\RareCut.exe"; Parameters: "--updated ""{srcexe}"""; WorkingDir: "{app}"; Flags: nowait skipifnotsilent; Check: FromApp

[UninstallRun]
Filename: "{app}\RareCut.exe"; Parameters: "--remove-integration"; Flags: runhidden waituntilterminated; RunOnceId: "RemoveExplorer"

[Code]
var
  UpdateComplete: Boolean;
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
      if WaitForSingleObject(Parent, 30000) <> 0 then
        Result := 'Rare Cut is still running.';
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
begin
  if FromApp and not UpdateComplete then
    MsgBox('Rare Cut could not finish updating. Close all Rare Cut windows and try again.', mbError, MB_OK);
end;
