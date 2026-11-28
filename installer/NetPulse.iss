; NetPulse installer (Inno Setup 6).
; NetPulse was called NetSpeedMeter up to version 1.0.2. The Legacy* defines below name what that
; version left behind (exe, shortcuts, startup entries), so installing over it cleans them up.
; Do not compile this by hand: run build\build.ps1, which passes the defines below.
;   /DChannel=Production|Staging  /DAppVersion=1.0.0  /DSourceDir=<publish folder>  /DOutputDir=<folder>

#ifndef Channel
  #define Channel "Production"
#endif
#ifndef AppVersion
  #error AppVersion is required. Build with build\build.ps1.
#endif
#ifndef SourceDir
  #error SourceDir is required. Build with build\build.ps1.
#endif
#ifndef OutputDir
  #error OutputDir is required. Build with build\build.ps1.
#endif

#if Channel == "Staging"
  #define AppName "NetPulse Staging"
  #define ExeName "NetPulse.Staging.exe"
  #define MutexName "Local\NetPulse.Staging.SingleInstance"
  #define AppIdGuid "{{D32C519B-72A0-41A3-8A77-1E343543EE40}"
  #define IconFile "..\src\NetPulse\Assets\app-staging.ico"
  #define SetupBaseName "NetPulse-Staging-Setup-" + AppVersion
  #define LegacyAppName "NetSpeedMeter Staging"
  #define LegacyExeName "NetSpeedMeter.Staging.exe"
  #define LegacyMutexName "Local\NetSpeedMeter.Staging.SingleInstance"
#elif Channel == "Production"
  #define AppName "NetPulse"
  #define ExeName "NetPulse.exe"
  #define MutexName "Local\NetPulse.SingleInstance"
  #define AppIdGuid "{{DF69A0F5-60B5-40C8-B3E1-AD9C7D855D80}"
  #define IconFile "..\src\NetPulse\Assets\app.ico"
  #define SetupBaseName "NetPulse-Setup-" + AppVersion
  #define LegacyAppName "NetSpeedMeter"
  #define LegacyExeName "NetSpeedMeter.exe"
  #define LegacyMutexName "Local\NetSpeedMeter.SingleInstance"
#else
  #error Channel must be Production or Staging.
#endif

#define RunKey "Software\Microsoft\Windows\CurrentVersion\Run"

[Setup]
; AppId must never change for a channel: it is how upgrades find the existing install, including one named NetSpeedMeter.
AppId={#AppIdGuid}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#AppName}
VersionInfoVersion={#AppVersion}
DefaultDirName={autopf}\{#AppName}
; Use the new folder name even when upgrading an install of the old name; [InstallDelete] clears the old folder.
UsePreviousAppDir=no
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
; Per-user install: no administrator prompt, installs under %LocalAppData%\Programs.
PrivilegesRequired=lowest
OutputDir={#OutputDir}
OutputBaseFilename={#SetupBaseName}
SetupIconFile={#IconFile}
UninstallDisplayIcon={app}\{#ExeName}
UninstallDisplayName={#AppName}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
CloseApplications=yes
RestartApplications=no

[Tasks]
Name: "startup"; Description: "Start {#AppName} when Windows starts"; GroupDescription: "Options:"
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[InstallDelete]
; Left behind by an install of the old name.
Type: files; Name: "{autopf}\{#LegacyAppName}\{#LegacyExeName}"
Type: files; Name: "{autopf}\{#LegacyAppName}\unins*.*"
Type: dirifempty; Name: "{autopf}\{#LegacyAppName}"
Type: files; Name: "{autoprograms}\{#LegacyAppName}.lnk"
Type: files; Name: "{autodesktop}\{#LegacyAppName}.lnk"

[Files]
Source: "{#SourceDir}\{#ExeName}"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#ExeName}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#ExeName}"; Tasks: desktopicon

[Registry]
; Same value name the app itself uses, so the in-app "Start with Windows" tick box shows it as on.
Root: HKCU; Subkey: "{#RunKey}"; ValueType: string; ValueName: "{#AppName}"; ValueData: """{app}\{#ExeName}"" --minimized"; Flags: uninsdeletevalue; Tasks: startup

[Run]
Filename: "{app}\{#ExeName}"; Description: "Start {#AppName} now"; Flags: nowait postinstall skipifsilent

[UninstallRun]
; Removes the elevated logon task if the app created one. Fails quietly when it needs admin rights.
Filename: "{sys}\schtasks.exe"; Parameters: "/Delete /TN ""{#AppName}"" /F"; Flags: runhidden; RunOnceId: "RemoveStartupTask"

[Code]
const
  WM_CLOSE = 16;
  CloseWaitSteps = 50;
  CloseWaitStepMilliseconds = 100;

{ Asks a running copy to exit cleanly (it saves settings and removes its tray icon), then waits for it. }
procedure CloseAppWindow(WindowName, MutexName: String);
var
  Wnd: HWND;
  Step: Integer;
begin
  Wnd := FindWindowByWindowName(WindowName);
  if Wnd = 0 then
    Exit;

  PostMessage(Wnd, WM_CLOSE, 0, 0);
  for Step := 1 to CloseWaitSteps do
  begin
    if not CheckForMutexes(MutexName) then
      Exit;
    Sleep(CloseWaitStepMilliseconds);
  end;
end;

{ Closes this app and a running copy of the old name (NetSpeedMeter). }
procedure CloseRunningApp();
begin
  CloseAppWindow('{#AppName}', '{#MutexName}');
  CloseAppWindow('{#LegacyAppName}', '{#LegacyMutexName}');
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  CloseRunningApp();
  Result := '';
end;

{ Removes the startup entries of an install of the old name. Its elevated logon task needs admin rights,
  so deleting that fails quietly here; the app removes it the next time it runs as administrator. }
procedure RemoveLegacyStartupEntries();
var
  ResultCode: Integer;
begin
  RegDeleteValue(HKEY_CURRENT_USER, '{#RunKey}', '{#LegacyAppName}');
  Exec(ExpandConstant('{sys}\schtasks.exe'), '/Delete /TN "{#LegacyAppName}" /F', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssPostInstall then
    RemoveLegacyStartupEntries();
end;

function InitializeUninstall(): Boolean;
begin
  CloseRunningApp();
  Result := True;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  { The app may have added its own startup entry; remove it whether or not setup created it. }
  if CurUninstallStep = usUninstall then
    RegDeleteValue(HKEY_CURRENT_USER, '{#RunKey}', '{#AppName}');
end;
