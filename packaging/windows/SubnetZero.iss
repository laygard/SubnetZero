; Installer for Windows, built by the release workflow.
; Installs only for the current user, so it needs no administrator and changes nothing else on the computer.
[Setup]
AppId={{6D6B4F0A-2B2F-4C53-9E0B-5B0C5E7A7A10}
AppName=SubnetZero
AppVersion={#Version}
AppPublisher=SubnetZero
AppPublisherURL=https://github.com/laygard/SubnetZero
VersionInfoVersion={#Code}
DefaultDirName={autopf}\SubnetZero
DefaultGroupName=SubnetZero
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
LicenseFile={#Source}\LICENSE.txt
OutputBaseFilename=SubnetZero-{#Version}-windows-setup
SetupIconFile=..\icon.ico
UninstallDisplayIcon={app}\SubnetZero.ico
Compression=lzma2
SolidCompression=yes
WizardStyle=modern

[Languages]
Name: "de"; MessagesFile: "compiler:Languages\German.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[InstallDelete]
; Files of the base game that an older version had must not stay behind.
Type: filesandordirs; Name: "{app}\mods\base"
Type: filesandordirs; Name: "{app}\mods\fun"
Type: filesandordirs; Name: "{app}\mods\examples"

[Files]
Source: "{#Source}\*"; DestDir: "{app}"; Flags: recursesubdirs createallsubdirs ignoreversion
Source: "..\icon.ico"; DestDir: "{app}"; DestName: "SubnetZero.ico"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\SubnetZero"; Filename: "{app}\SubnetZero.exe"; IconFilename: "{app}\SubnetZero.ico"
Name: "{autodesktop}\SubnetZero"; Filename: "{app}\SubnetZero.exe"; IconFilename: "{app}\SubnetZero.ico"; Tasks: desktopicon

[Run]
Filename: "{app}\SubnetZero.exe"; Description: "{cm:LaunchProgram,SubnetZero}"; Flags: nowait postinstall skipifsilent
