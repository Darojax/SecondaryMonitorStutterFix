#define MyAppName "Secondary Monitor Stutter Fix"
#define MyAppVersion "1.0.3"
#define MyAppPublisher "SecondaryMonitorStutterFix"
#define MyAppExeName "SecondaryMonitorStutterFix.exe"
#define MySourceDir "..\artifacts\portable-v1.0.3"

[Setup]
AppId={{DE15DB61-5810-4ABC-A428-5EB7716DA18F}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
UninstallDisplayName={#MyAppName}
UninstallDisplayIcon={app}\{#MyAppExeName}
SetupIconFile=..\assets\SecondaryMonitorStutterFix.ico
DefaultDirName={localappdata}\Programs\SecondaryMonitorStutterFix
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
OutputDir=..\release
#ifdef TestBuild
OutputBaseFilename=SecondaryMonitorStutterFix-Setup-{#MyAppVersion}-Test
#else
OutputBaseFilename=SecondaryMonitorStutterFix-Setup-{#MyAppVersion}
#endif
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern dynamic
CloseApplications=yes
RestartApplications=no
#ifndef TestBuild
AppMutex=Local\SecondaryMonitorStutterFix-7D4D37BB
#endif

[Tasks]
Name: "startup"; Description: "Start automatically when I sign in"; GroupDescription: "Additional options:"; Flags: checkedonce

[Files]
Source: "{#MySourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{userprograms}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"
Name: "{userstartup}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Parameters: "--background"; WorkingDir: "{app}"; Tasks: startup

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "Launch {#MyAppName}"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
Type: files; Name: "{userstartup}\{#MyAppName}.lnk"
