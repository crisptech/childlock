; Builds ChildLock-Setup.exe with Inno Setup 6:
;   dotnet publish src/ChildLock -c Release -o publish
;   ISCC.exe installer\ChildLock.iss
; Version, company and product name come from the published exe.

#ifndef Exe
  #define Exe "..\publish\ChildLock.exe"
#endif
#define AppName "ChildLock"
#define AppVersion GetStringFileInfo(Exe, "ProductVersion")
#define Url "https://github.com/crisptech/childlock"

[Setup]
; Never change the AppId: Windows and winget recognize the installed copy by it.
AppId={{0EC3812E-50AB-4CFF-BEF4-F02793903C82}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher=Crisp Tech
AppPublisherURL={#Url}
AppSupportURL={#Url}/issues
AppUpdatesURL={#Url}/releases/latest
AppCopyright=Copyright (c) 2026 Crisp Tech
VersionInfoVersion={#AppVersion}
; ChildLock starts with admin rights at sign-in, so its folder must be one only admins can change.
; That's why there is no folder page, and PrepareToInstall refuses any other folder.
PrivilegesRequired=admin
DefaultDirName={autopf}\{#AppName}
DisableDirPage=yes
UsePreviousAppDir=no
DisableProgramGroupPage=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
; ChildLock is asked to close with --quit, which a lock refuses. Never force it.
CloseApplications=no
; Leaves "Setup Log ....txt" in the temp folder, the only trace of what an unattended update did.
SetupLogging=yes
RestartApplications=no
SetupIconFile=..\src\ChildLock\Assets\childlock.ico
UninstallDisplayIcon={app}\ChildLock.exe
UninstallDisplayName={#AppName}
WizardStyle=modern dynamic
; ChildLock.exe --export-shots writes this picture as icon-app-256.png.
WizardSmallImageFile=setup-icon.png
WizardSmallImageFileDynamicDark=setup-icon.png
Compression=lzma2/max
SolidCompression=yes
OutputDir=..\publish
OutputBaseFilename=ChildLock-Setup

[Messages]
ReadyLabel2b=ChildLock goes in the Program Files folder, where only an administrator can change it.%n%nClick Install to continue.

[Files]
Source: "{#Exe}"; DestDir: "{app}"; DestName: "ChildLock.exe"; Flags: ignoreversion

[Icons]
; The id lets Windows show ChildLock's notifications under its own name. Must match TrayIcon.AppId and HasInstalledShortcut.
Name: "{commonprograms}\{#AppName}"; Filename: "{app}\ChildLock.exe"; AppUserModelID: "CrispTech.ChildLock"

[Run]
Filename: "{app}\ChildLock.exe"; Description: "Start ChildLock"; Flags: postinstall nowait skipifsilent runasoriginaluser

[Code]
const
  Mutexes = 'Local\CrispTech.ChildLock,Local\PureTech.ChildLock';
  TaskName = 'CrispTech\ChildLock';

var
  WasRunning: Boolean;

function SetEnvironmentVariable(Name, Value: String): Boolean;
  external 'SetEnvironmentVariableW@kernel32.dll stdcall';

{ Runs a program without a window and returns its exit code, or -1 if it couldn't start.
  Should the .NET runtime be missing, it fails quietly instead of showing a dialog behind the wizard. }
function RunHidden(FileName, Params: String): Integer;
begin
  SetEnvironmentVariable('DOTNET_DISABLE_GUI_ERRORS', '1');
  if not Exec(FileName, Params, '', SW_HIDE, ewWaitUntilTerminated, Result) then
    Result := -1;
  SetEnvironmentVariable('DOTNET_DISABLE_GUI_ERRORS', '');
  Log(Format('%s %s -> %d', [FileName, Params, Result]));
end;

{ A running exe can't be opened for writing. Catches a copy that another signed-in user has open. }
function InUse(FileName: String): Boolean;
var
  Stream: TFileStream;
begin
  Result := False;
  if not FileExists(FileName) then exit;
  try
    Stream := TFileStream.Create(FileName, fmOpenReadWrite or fmShareDenyNone);
    Stream.Free;
  except
    Result := True;
  end;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  Result := '';
  if CompareText(ExpandConstant('{app}'), ExpandConstant('{autopf}\{#AppName}')) <> 0 then
  begin
    Result := 'ChildLock can only be installed in ' + ExpandConstant('{autopf}\{#AppName}') + '. To use another folder, download the single ChildLock.exe instead.';
    exit;
  end;

  if CheckForMutexes(Mutexes) then
  begin
    WasRunning := True;
    ExtractTemporaryFile('ChildLock.exe');
    if RunHidden(ExpandConstant('{tmp}\ChildLock.exe'), '--quit') <> 0 then
    begin
      Result := 'ChildLock is still running, and it is locked, busy or too old to be closed from here. Click its padlock near the clock, choose Exit, then try again.';
      exit;
    end;
  end;

  if InUse(ExpandConstant('{app}\ChildLock.exe')) then
    Result := 'ChildLock.exe is in use, perhaps by someone else who is signed in on this PC. Close it there, then try again.';
end;

{ After an unattended update, bring ChildLock back. The sign-in task starts it with admin rights and no prompt. }
procedure StartAgain;
var
  Exe: String;
  Code: Integer;
begin
  Exe := ExpandConstant('{app}\ChildLock.exe');
  if RunHidden(ExpandConstant('{cmd}'), '/C "schtasks /Query /TN "' + TaskName + '" /XML | find /I "' + Exe + '""') = 0 then
    if RunHidden(ExpandConstant('{sys}\schtasks.exe'), '/Run /TN "' + TaskName + '"') = 0 then exit;
  ExecAsOriginalUser(Exe, '', '', SW_SHOWNORMAL, ewNoWait, Code);
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if (CurStep = ssPostInstall) and WizardSilent and WasRunning then StartAgain;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Exe: String;
begin
  if CurUninstallStep <> usUninstall then exit;
  Exe := ExpandConstant('{app}\ChildLock.exe');

  if CheckForMutexes(Mutexes) then
    if RunHidden(Exe, '--quit') <> 0 then
    begin
      if not UninstallSilent then
        MsgBox('ChildLock is still running, and it is locked or busy. Click its padlock near the clock, choose Exit, then uninstall again.', mbError, MB_OK);
      Abort;
    end;

  { The sign-in entry, notifications and cached icon. Settings stay. }
  RunHidden(Exe, '--uninstall --quiet');
end;
