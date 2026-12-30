; Installer for Kaiju Thermals. Built by tools/package.ps1, which passes AppVersion, AppFiles and OutputDir.
#define AppName "Kaiju Thermals"
#define AppExe "KaijuThermals.exe"
#define AppGuid "{B6C1B0B4-6E0B-4B57-9C55-3C0E5B1D7A42}"
#define AppUrl "https://github.com/Juanpro621/kaiju-thermals"

[Setup]
AppId={{#AppGuid}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher=Pablo Orantes
AppPublisherURL={#AppUrl}
AppSupportURL={#AppUrl}/issues
AppUpdatesURL={#AppUrl}/releases/latest
VersionInfoVersion={#AppVersion}
; The kaiju can start as administrator, so it must live where other programs can't change it: no folder choice.
PrivilegesRequired=admin
DefaultDirName={autopf}\KaijuThermals
DisableDirPage=yes
DisableProgramGroupPage=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
; The kaiju is closed in PrepareToInstall, wherever it runs from.
CloseApplications=no
; The task checkboxes show the current state instead (see CurPageChanged).
UsePreviousTasks=no
SetupIconFile=..\src\KaijuMonitor\Assets\kaiju.ico
UninstallDisplayIcon={app}\{#AppExe}
UninstallDisplayName={#AppName}
WizardStyle=modern
Compression=lzma2/max
SolidCompression=yes
LZMAUseSeparateProcess=yes
OutputDir={#OutputDir}
OutputBaseFilename=KaijuThermals-{#AppVersion}-setup

[Tasks]
Name: startup; Description: "Start with Windows"
Name: cputemp; Description: "Enable CPU temperature (runs the kaiju as administrator, and installs the PawnIO driver if it's missing)"

[InstallDelete]
; Libraries an older version had and this one doesn't.
Type: files; Name: "{app}\*.dll"

[Files]
Source: "{#AppFiles}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"

[UninstallDelete]
Type: files; Name: "{app}\settings.json"

[Code]
const
  EntryName = 'KaijuThermals';
  RunKey = 'Software\Microsoft\Windows\CurrentVersion\Run';
  UninstallKey = 'SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\';

var
  TasksDetected: Boolean;

{ ---- Startup entries: the same two that Autostart.cs uses }

function StartupTaskExe: String;
var
  Service: Variant;
begin
  Result := '';
  try
    Service := CreateOleObject('Schedule.Service');
    Service.Connect;
    Result := Service.GetFolder('\').GetTask(EntryName).Definition.Actions.Item(1).Path;
  except
    Log('No startup task: ' + GetExceptionMessage);
  end;
end;

function StartupRunKeyExe: String;
begin
  Result := '';
  if RegQueryStringValue(HKCU, RunKey, EntryName, Result) then
    Result := RemoveQuotes(Result);
end;

procedure RemoveStartupTask;
var
  Code: Integer;
begin
  Exec(ExpandConstant('{sys}\schtasks.exe'), '/Delete /TN ' + EntryName + ' /F', '', SW_HIDE, ewWaitUntilTerminated, Code);
end;

function IsInstalledExe(const Exe: String): Boolean;
begin
  Result := CompareText(Exe, ExpandConstant('{app}\{#AppExe}')) = 0;
end;

{ ---- Helpers }

function IsPawnIoInstalled: Boolean;
begin
  Result := RegKeyExists(HKLM64, UninstallKey + 'PawnIO');
end;

function SettingsFolder: String;
begin
  Result := ExpandConstant('{localappdata}\KaijuThermals');
end;

{ Asks the kaiju's window to close, and forces it after 4 seconds. taskkill can't do the asking (it doesn't
  find the overlay window), but returns 128 once there is no kaiju left. }
procedure CloseKaiju;
var
  Attempt, Code: Integer;
  Window: HWND;
  Args: String;
begin
  for Attempt := 1 to 14 do
  begin
    Window := FindWindowByWindowName('Kaiju Monitor');
    if (Attempt = 1) and (Window <> 0) then PostMessage(Window, 16 { WM_CLOSE }, 0, 0);
    Args := '/IM {#AppExe}';
    if Attempt > 8 then Args := Args + ' /F';
    if not Exec(ExpandConstant('{sys}\taskkill.exe'), Args, '', SW_HIDE, ewWaitUntilTerminated, Code) then exit;
    if Code = 128 then
    begin
      Log('Kaiju closed, attempt ' + IntToStr(Attempt));
      exit;
    end;
    Sleep(500);
  end;
end;

{ ---- Install }

procedure CurPageChanged(CurPageID: Integer);
var
  FirstInstall, Startup, CpuTemp: Boolean;
  Selection: String;
begin
  if (CurPageID <> wpSelectTasks) or TasksDetected then exit;
  TasksDetected := True;
  if (ExpandConstant('{param:TASKS|?}') <> '?') or (ExpandConstant('{param:MERGETASKS|?}') <> '?') then exit;

  { Show how the kaiju is set up now. The startup task means CPU temperature is on, the Run key that it's off.
    With neither, a first install suggests starting with Windows, and CPU temperature if the driver is there. }
  FirstInstall := not RegKeyExists(HKLM64, UninstallKey + '{#AppGuid}_is1');
  Startup := (StartupTaskExe <> '') or (StartupRunKeyExe <> '') or FirstInstall;
  CpuTemp := (StartupTaskExe <> '') or (FirstInstall and (StartupRunKeyExe = '') and IsPawnIoInstalled);
  if Startup then Selection := 'startup' else Selection := '!startup';
  if CpuTemp then Selection := Selection + ',cputemp' else Selection := Selection + ',!cputemp';
  Log('Preselected tasks: ' + Selection);
  WizardSelectTasks(Selection);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  CloseKaiju;
  Result := '';
end;

{ Brings the settings of a portable kaiju along if it was set to start with Windows (that's how we find it). }
procedure CopyPortableSettings;
var
  OldExe: String;
begin
  OldExe := StartupTaskExe;
  if OldExe = '' then OldExe := StartupRunKeyExe;
  if (OldExe = '') or IsInstalledExe(OldExe) or FileExists(SettingsFolder + '\settings.json') then exit;
  if CopyFile(ExtractFilePath(OldExe) + 'settings.json', ExpandConstant('{app}\settings.json'), False) then
    Log('Copied settings from ' + ExtractFilePath(OldExe));
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  Exe, Args: String;
  Code: Integer;
begin
  if CurStep <> ssPostInstall then exit;
  Exe := ExpandConstant('{app}\{#AppExe}');

  CopyPortableSettings;
  { The kaiju adds the right entry back below if startup is ticked. }
  RemoveStartupTask;
  RegDeleteValue(HKCU, RunKey, EntryName);

  { PawnIO's installer has its own window, so never open it in a silent install. }
  if WizardIsTaskSelected('cputemp') and not IsPawnIoInstalled and not WizardSilent then
  begin
    WizardForm.StatusLabel.Caption := 'Waiting for the PawnIO driver installer...';
    Exec(Exe, '--install-driver', '', SW_SHOWNORMAL, ewWaitUntilTerminated, Code);
  end;

  Args := '--restarted';
  if WizardIsTaskSelected('startup') then Args := Args + ' --start-with-windows';
  if WizardIsTaskSelected('cputemp') and IsPawnIoInstalled then
    Exec(Exe, Args, '', SW_SHOWNORMAL, ewNoWait, Code)
  else
    ExecAsOriginalUser(Exe, Args, '', SW_SHOWNORMAL, ewNoWait, Code);
end;

{ ---- Uninstall }

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usUninstall then
  begin
    CloseKaiju;
    { Leave the entry alone if it belongs to a portable copy. }
    if IsInstalledExe(StartupTaskExe) then RemoveStartupTask;
    if IsInstalledExe(StartupRunKeyExe) then RegDeleteValue(HKCU, RunKey, EntryName);
  end;

  if (CurUninstallStep = usPostUninstall) and not UninstallSilent then
  begin
    if DirExists(SettingsFolder) and
       (MsgBox('Also delete your kaiju''s settings (size, position and temperature limits)?', mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES) then
      DelTree(SettingsFolder, True, True, True);
    if IsPawnIoInstalled then
      MsgBox('The PawnIO driver, used for CPU temperature, is still installed because other hardware monitors may need it.' + #13#10#13#10 +
        'If you don''t use any, you can remove PawnIO in Windows Settings > Apps.', mbInformation, MB_OK);
  end;
end;
