; FalcoN Toolkit – Inno Setup sablon (Inno Setup 6, https://jrsoftware.org/isinfo.php)
; Előbb futtasd: .\Installer\publish.ps1   → Installer\publish\win-x64\FalcoN.Toolkit.exe
; Majd: ISCC.exe Installer\FalcoN.Toolkit.iss
; Felhasználói telepítés: NEM kér rendszergazdai jogot.

#define AppName "FalcoN Toolkit"
#define AppVersion "0.1.0"
#define AppExe "FalcoN.Toolkit.exe"

[Setup]
AppId={{7C1E3B52-6E0F-4E55-9C59-F41C0A1E2B10}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher=FalcoN
DefaultDirName={localappdata}\Programs\FalcoN Toolkit
DefaultGroupName={#AppName}
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=output
OutputBaseFilename=FalcoN-Toolkit-Setup-{#AppVersion}
SetupIconFile=..\FalcoN.Toolkit\Assets\falcon.ico
UninstallDisplayIcon={app}\{#AppExe}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
MinVersion=10.0

[Languages]
Name: "hungarian"; MessagesFile: "compiler:Languages\Hungarian.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "publish\win-x64\{#AppExe}"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{group}\{cm:UninstallProgram,{#AppName}}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent

; A beállítások (%APPDATA%\FalcoN Toolkit) és a mentések eltávolításkor szándékosan megmaradnak.
