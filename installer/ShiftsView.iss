#define MyAppName "Смены"
#define MyAppVersion "1.0.0"
#define MyAppPublisher "Arseniys1"
#define MyAppURL "https://github.com/Arseniys1/shifts-view"
#define MyAppExeName "ShiftsView.exe"

[Setup]
; Один и тот же AppId для всех версий — чтобы обновление ставилось поверх.
AppId={{B97105F5-A019-49D4-9898-F028310ADC0C}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}/issues
AppUpdatesURL={#MyAppURL}/releases
AppCopyright=© 2026 {#MyAppPublisher}
DefaultDirName={localappdata}\Programs\ShiftsView
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
DisableWelcomePage=no
PrivilegesRequired=lowest
AllowNoIcons=yes
OutputDir=..\dist
OutputBaseFilename=ShiftsView-1.0.0-Setup
SetupIconFile=..\src\ShiftsView\Assets\app.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
UninstallDisplayName={#MyAppName}
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
MinVersion=10.0
AppMutex=Local\ShiftsView.SingleInstance
CloseApplications=yes
RestartApplications=no
SetupLogging=yes
LanguageDetectionMethod=uilanguage
VersionInfoVersion=1.0.0.0
VersionInfoProductVersion=1.0.0
VersionInfoProductName={#MyAppName}
VersionInfoDescription=Смены — под кем открывать смену
VersionInfoCompany={#MyAppPublisher}

[Languages]
Name: "russian"; MessagesFile: "compiler:Languages\Russian.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "..\dist\ShiftsView.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\dist\ShiftsView.exe.config"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\README.md"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent
