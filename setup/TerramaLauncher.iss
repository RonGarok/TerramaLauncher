#ifndef AppVersion
  #define AppVersion "2.0.4"
#endif

#define AppName "Terrama Launcher"
#define AppExeName "TerraMaLauncher.exe"

[Setup]
AppId={{8F9D7FD4-B92D-4D0A-9A30-5E176E7AA001}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher=Terrama
DefaultDirName={localappdata}\Programs\Terrama Launcher
DefaultGroupName=Terrama Launcher
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
SetupIconFile=..\Ui\terrama.ico
UninstallDisplayIcon={app}\{#AppExeName}
OutputDir=Output
OutputBaseFilename=TerramaLauncher-Setup-x64
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern

[Languages]
Name: "french"; MessagesFile: "compiler:Languages\French.isl"

[Tasks]
Name: "desktopicon"; Description: "Créer un raccourci sur le Bureau"; GroupDescription: "Raccourcis supplémentaires :"; Flags: unchecked

[Files]
Source: "..\publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\Terrama Launcher"; Filename: "{app}\{#AppExeName}"
Name: "{autodesktop}\Terrama Launcher"; Filename: "{app}\{#AppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExeName}"; Description: "Lancer Terrama Launcher"; Flags: postinstall nowait skipifsilent
