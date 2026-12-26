; Built by release.cmd. Per-user install, no administrator rights needed.
#define Exe "bin\WinControlCenter.exe"
#define Version GetStringFileInfo(Exe, "ProductVersion")

[Setup]
AppId={{7D0B5C9E-3B0F-4B7C-9C55-6E2A4F1D8A31}
AppName={cm:MyName}
AppVersion={#Version}
AppVerName={cm:MyName} {#Version}
AppPublisher=Jack
VersionInfoVersion={#Version}
DefaultDirName={autopf}\WinControlCenter
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.22000
DisableProgramGroupPage=yes
DisableDirPage=yes
DisableReadyPage=yes
CloseApplications=no
WizardStyle=modern
SetupIconFile=src\app.ico
UninstallDisplayName={cm:MyName}
UninstallDisplayIcon={app}\WinControlCenter.exe
ShowLanguageDialog=no
OutputDir=dist
OutputBaseFilename=WinControlCenter-Setup

[Languages]
; Picked by the Windows display language; the first one is the fallback.
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "zh"; MessagesFile: "installer\ChineseSimplified.isl"

[CustomMessages]
en.MyName=WinControlCenter
zh.MyName=Win 控制中心
en.AutoStart=Start with Windows
zh.AutoStart=开机自动启动
en.Desktop=Create a desktop shortcut
zh.Desktop=创建桌面快捷方式
en.OpenNow=Open WinControlCenter now
zh.OpenNow=立即打开 Win 控制中心

[Tasks]
; Fresh installs only: an upgrade must not undo what the user chose in the app since.
Name: "autostart"; Description: "{cm:AutoStart}"; Check: not IsUpgrade
Name: "desktopicon"; Description: "{cm:Desktop}"; Flags: unchecked

[Files]
Source: "{#Exe}"; DestDir: "{app}"; Flags: ignoreversion
Source: "LICENSE"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{cm:MyName}"; Filename: "{app}\WinControlCenter.exe"
Name: "{autodesktop}\{cm:MyName}"; Filename: "{app}\WinControlCenter.exe"; Tasks: desktopicon

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "WinControlCenter"; ValueData: """{app}\WinControlCenter.exe"" --tray"; Tasks: autostart

[Run]
Filename: "{app}\WinControlCenter.exe"; Description: "{cm:OpenNow}"; Flags: nowait postinstall skipifsilent
; Silent installs and upgrades (winget): back to the tray without opening the panel.
Filename: "{app}\WinControlCenter.exe"; Parameters: "--tray"; Flags: nowait skipifnotsilent

[Code]
const
  RunKey = 'Software\Microsoft\Windows\CurrentVersion\Run';
  ApprovedKey = 'Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run';

function IsUpgrade: Boolean;
begin
  Result := RegKeyExists(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{7D0B5C9E-3B0F-4B7C-9C55-6E2A4F1D8A31}_is1');
end;

{ Closes any running copy, portable ones included, so the file can be replaced. }
function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Code: Integer;
begin
  ExtractTemporaryFile('WinControlCenter.exe');
  Exec(ExpandConstant('{tmp}\WinControlCenter.exe'), '--quit', '', SW_HIDE, ewWaitUntilTerminated, Code);
  Result := '';
end;

procedure CurUninstallStepChanged(Step: TUninstallStep);
var
  Code: Integer;
  Command: String;
begin
  if Step <> usUninstall then Exit;
  Exec(ExpandConstant('{app}\WinControlCenter.exe'), '--quit', '', SW_HIDE, ewWaitUntilTerminated, Code);
  { The entry may belong to a portable copy; remove only our own. }
  if RegQueryStringValue(HKCU, RunKey, 'WinControlCenter', Command)
    and (Pos(Lowercase(ExpandConstant('{app}\')), Lowercase(Command)) > 0) then
  begin
    RegDeleteValue(HKCU, RunKey, 'WinControlCenter');
    RegDeleteValue(HKCU, ApprovedKey, 'WinControlCenter');
  end;
  RegDeleteKeyIncludingSubkeys(HKCU, 'Software\WinControlCenter');
end;
