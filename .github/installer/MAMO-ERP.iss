; MAMO ERP - Windows installer
; The application database is stored under LocalAppData and is never removed by upgrades.

#define MyAppName "MAMO ERP"
#define MyAppVersion "1.0.0"
#define MyAppPublisher "إدارة أحمد نوار المامو"
#define MyAppExeName "MAMO.ERP.exe"

[Setup]
AppId={{B4E6D3A2-7D8C-4C8D-9A31-5B1D9E0A6F42}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={autopf}\MAMO ERP
DefaultGroupName=MAMO ERP
DisableProgramGroupPage=yes
OutputDir=..\..\publish\setup
OutputBaseFilename=MAMO-ERP-Setup-x64
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64
ArchitecturesInstallIn64BitMode=x64
PrivilegesRequired=admin
UninstallDisplayName={#MyAppName}
CloseApplications=yes
RestartApplications=no

[Tasks]
Name: "desktopicon"; Description: "إنشاء اختصار على سطح المكتب"; GroupDescription: "اختصارات إضافية:"; Flags: unchecked

[Files]
Source: "..\..\publish\MAMO_ERP_Windows_x64\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\MAMO ERP"; Filename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\MAMO ERP"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "تشغيل MAMO ERP"; Flags: postinstall nowait skipifsilent
