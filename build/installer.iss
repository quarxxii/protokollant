; Protokollant - Inno Setup 6
;
; Aufruf (macht build\build.ps1):
;   ISCC /DAppVersion=0.1.0 /DSourceDir=<Repo>\dist\app build\installer.iss
; Ergebnis: dist\Protokollant-Setup-<Version>.exe
;
; Installation pro Benutzer, ohne Administratorrechte (Zielordner: %LOCALAPPDATA%\Programs\Protokollant).
; Die Deinstallation entfernt bewusst KEINE Protokolle (Dokumente\Laborprotokolle) und keine Einstellungen.

#ifndef AppVersion
  #define AppVersion "0.0.0"
#endif
#ifndef SourceDir
  #define SourceDir "..\dist\app"
#endif

#define AppName "Protokollant"
#define AppExe  "Protokollant.exe"

[Setup]
; Feste Kennung: Updates erkennen die bestehende Installation. Nicht aendern!
AppId={{B6B3E4C2-5D1A-4E7B-9C58-3F2A8D6E1C47}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
VersionInfoVersion={#AppVersion}
DefaultDirName={autopf}\{#AppName}
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
OutputDir=..\dist
OutputBaseFilename=Protokollant-Setup-{#AppVersion}
SetupIconFile=..\src\Protokollant.App\Assets\app.ico
UninstallDisplayIcon={app}\{#AppExe}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
RestartApplications=no

[Languages]
Name: "german"; MessagesFile: "compiler:Languages\German.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#SourceDir}\{#AppExe}"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent
