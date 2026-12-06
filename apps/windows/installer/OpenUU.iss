#ifndef MyAppVersion
  #define MyAppVersion "0.8.1"
#endif

#ifndef PublishDir
  #define PublishDir "..\..\..\build\OpenUU-Windows"
#endif

#ifndef OutputDir
  #define OutputDir "..\..\..\build"
#endif

#ifndef OutputBaseFilename
  #define OutputBaseFilename "OpenUU-Windows-x64-Setup"
#endif

#define MyAppName "OpenUU"
#define MyAppPublisher "OpenUU"
#define MyAppURL "https://openuu.1kb.ren"
#define MyAppExeName "OpenUU.exe"

[Setup]
AppId={{7D5D28B8-88F0-4E19-9A62-6D18F8B41A2E}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} v{#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL=https://github.com/onekb/OpenUU/issues
AppUpdatesURL=https://github.com/onekb/OpenUU/releases/latest
DefaultDirName={autopf}\{#MyAppName}
DisableProgramGroupPage=yes
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir={#OutputDir}
OutputBaseFilename={#OutputBaseFilename}
SetupIconFile=..\OpenUUApp\Resources\AppIcon.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
UninstallDisplayName={#MyAppName}
Compression=lzma2/fast
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
RestartApplications=no
VersionInfoVersion={#MyAppVersion}.0
VersionInfoCompany={#MyAppPublisher}
VersionInfoDescription={#MyAppName} Windows Installer (Controller & Host)
VersionInfoProductName={#MyAppName}

[Languages]
Name: "chinesesimplified"; MessagesFile: "compiler:Default.isl,ChineseSimplified.isl"
Name: "chinesetraditional"; MessagesFile: "compiler:Default.isl,ChineseTraditional.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "japanese"; MessagesFile: "compiler:Languages\Japanese.isl"
Name: "korean"; MessagesFile: "compiler:Languages\Korean.isl"
Name: "german"; MessagesFile: "compiler:Languages\German.isl"
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"
Name: "french"; MessagesFile: "compiler:Languages\French.isl"
Name: "brazilianportuguese"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"
Name: "russian"; MessagesFile: "compiler:Languages\Russian.isl"

[CustomMessages]
chinesesimplified.ShortcutComment=OpenUU - 免费开源远程控制与单应用无缝窗口工具
chinesetraditional.ShortcutComment=OpenUU - 免費開源遠端控制與單應用無縫視窗工具
english.ShortcutComment=OpenUU - Free open-source remote control & seamless app windows
japanese.ShortcutComment=OpenUU - 無料・オープンソースのリモート操作＆シームレスアプリウィンドウツール
korean.ShortcutComment=OpenUU - 무료 오픈소스 원격 제어 및 개별 앱 창 도구
german.ShortcutComment=OpenUU – Kostenlose Open-Source-Fernsteuerung & nahtlose App-Fenster
spanish.ShortcutComment=OpenUU - Control remoto gratuito y de código abierto con ventanas integradas
french.ShortcutComment=OpenUU - Contrôle à distance gratuit et open source avec fenêtres d'applications transparentes
brazilianportuguese.ShortcutComment=OpenUU - Controle remoto gratuito e open source com janelas individuais
russian.ShortcutComment=OpenUU — бесплатное удалённое управление и бесшовные окна приложений

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Comment: "{cm:ShortcutComment}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon; Comment: "{cm:ShortcutComment}"

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent shellexec

[Code]
const
  EVENT_MODIFY_STATE = $0002;

function OpenEventW(dwDesiredAccess: Cardinal; bInheritHandle: BOOL; lpName: string): THandle;
  external 'OpenEventW@kernel32.dll stdcall';
function SetEvent(hEvent: THandle): BOOL;
  external 'SetEvent@kernel32.dll stdcall';
function CloseHandle(hObject: THandle): BOOL;
  external 'CloseHandle@kernel32.dll stdcall';

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  EvHandle: THandle;
begin
  Result := '';
  EvHandle := OpenEventW(EVENT_MODIFY_STATE, False, 'Local\OpenUU.TakeoverExit.v1');
  if EvHandle <> 0 then
  begin
    SetEvent(EvHandle);
    CloseHandle(EvHandle);
    Sleep(900);
  end;
end;
