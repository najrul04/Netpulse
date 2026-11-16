; NetSpeedMeter installer (Inno Setup 6).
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
  #define AppName "NetSpeedMeter Staging"
  #define ExeName "NetSpeedMeter.Staging.exe"
  #define MutexName "Local\NetSpeedMeter.Staging.SingleInstance"
  #define AppIdGuid "{{D32C519B-72A0-41A3-8A77-1E343543EE40}"
  #define IconFile "..\src\NetSpeedMeter\Assets\app-staging.ico"
  #define SetupBaseName "NetSpeedMeter-Staging-Setup-" + AppVersion
#elif Channel == "Production"
  #define AppName "NetSpeedMeter"
  #define ExeName "NetSpeedMeter.exe"
  #define MutexName "Local\NetSpeedMeter.SingleInstance"
  #define AppIdGuid "{{DF69A0F5-60B5-40C8-B3E1-AD9C7D855D80}"
  #define IconFile "..\src\NetSpeedMeter\Assets\app.ico"
  #define SetupBaseName "NetSpeedMeter-Setup-" + AppVersion
#else
  #error Channel must be Production or Staging.
#endif

#define RunKey "Software\Microsoft\Windows\CurrentVersion\Run"

[Setup]
; AppId must never change for a channel: it is how upgrades find the existing install.
AppId={#AppIdGuid}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#AppName}
VersionInfoVersion={#AppVersion}
DefaultDirName={autopf}\{#AppName}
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
procedure CloseRunningApp();
var
  Wnd: HWND;
  Step: Integer;
begin
  Wnd := FindWindowByWindowName('{#AppName}');
  if Wnd = 0 then
    Exit;

  PostMessage(Wnd, WM_CLOSE, 0, 0);
  for Step := 1 to CloseWaitSteps do
  begin
    if not CheckForMutexes('{#MutexName}') then
      Exit;
    Sleep(CloseWaitStepMilliseconds);
  end;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  CloseRunningApp();
  Result := '';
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
