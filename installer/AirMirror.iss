; Inno Setup 6 script for Air Mirror.
; STATUS: written but NOT built or run on any machine yet. Build with:  iscc installer\AirMirror.iss
; Run scripts\publish.ps1 first: this packages dist\AirMirror.
;
; It installs for all users under Program Files, which needs administrator approval once, at install time.
; That is deliberate: the small helper that can add the firewall rule runs elevated, so it must not sit in a
; folder that ordinary programs running as you are able to rewrite.

#define AppName "Air Mirror"
#define AppVersion "0.1.0"

[Setup]
AppId={{B6A2F2F4-5C0B-4A53-9D0B-6B0E3B2C7A11}
AppName={#AppName}
AppVersion={#AppVersion}
DefaultDirName={autopf}\{#AppName}
DisableProgramGroupPage=yes
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\dist
OutputBaseFilename=AirMirror-Setup-{#AppVersion}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
UninstallDisplayName={#AppName}
UninstallDisplayIcon={app}\AirMirror.exe

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; Flags: unchecked

[Files]
Source: "..\dist\AirMirror\*"; DestDir: "{app}"; Flags: recursesubdirs createallsubdirs ignoreversion

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\AirMirror.exe"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\AirMirror.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\AirMirror.exe"; Description: "Start {#AppName}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
; Removes only the rule named "Air Mirror receiver", if there is one. Nothing else is touched.
Filename: "{app}\AirMirror.Helper.exe"; Parameters: "remove-firewall-rule"; RunOnceId: "RemoveAirMirrorFirewallRule"; Flags: runhidden
