; Installer for the GitHub release. Build it with build-release.ps1 (needs Inno Setup 6).
; Installs for the current user only, so Windows does not ask for administrator rights.

#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif
#ifndef SourceDir
  #define SourceDir "..\..\release\app"
#endif
#ifndef OutDir
  #define OutDir "..\..\release"
#endif

[Setup]
AppId={{6F2B7C1E-9A4D-4E3B-8B1A-BD0E7E7A2C10}
AppName=BD Meter
AppVersion={#AppVersion}
AppVerName=BD Meter {#AppVersion}
AppPublisher=BD Meter
DefaultDirName={localappdata}\Programs\BD Meter
DefaultGroupName=BD Meter
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
OutputDir={#OutDir}
OutputBaseFilename=BDMeter-{#AppVersion}-setup-win-x64
SetupIconFile=..\..\app.ico
UninstallDisplayIcon={app}\BDMeter.exe
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
RestartApplications=no

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "de"; MessagesFile: "compiler:Languages\German.isl"
Name: "es"; MessagesFile: "compiler:Languages\Spanish.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\BD Meter"; Filename: "{app}\BDMeter.exe"
Name: "{autodesktop}\BD Meter"; Filename: "{app}\BDMeter.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\BDMeter.exe"; Description: "{cm:LaunchProgram,BD Meter}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
; removes the start-with-Windows entry and, if admin mode was on, its scheduled task (Windows may ask once)
Filename: "{app}\BDMeter.exe"; Parameters: "--uninstall-cleanup"; Flags: waituntilterminated; RunOnceId: "BDMeterCleanup"

[UninstallDelete]
Type: filesandordirs; Name: "{app}"
