[Setup]
AppId={{1A560AA4-55B3-42DA-A73A-B21D330A5F03}
AppName=PowerPilot
AppVersion=1.2.0
AppPublisher=Banti Kumar
AppPublisherURL=https://github.com/bantikumarsatlokashram/PowerPilot
AppSupportURL=https://github.com/bantikumarsatlokashram/PowerPilot/issues
AppUpdatesURL=https://github.com/bantikumarsatlokashram/PowerPilot/releases
VersionInfoCompany=Banti Kumar
VersionInfoDescription=PowerPilot Setup
VersionInfoProductName=PowerPilot
VersionInfoVersion=1.2.0.0
VersionInfoProductVersion=1.2.0.0
DefaultDirName={autopf}\PowerPilot
DisableDirPage=yes
UsePreviousAppDir=no
DefaultGroupName=PowerPilot
DisableProgramGroupPage=yes
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
OutputDir={#Bin}
OutputBaseFilename=PowerPilot-Setup
SetupIconFile=Pilot.ico
UninstallDisplayIcon={app}\PowerPilot.exe
WizardStyle=modern
Compression=zip/1
SolidCompression=no
CloseApplications=yes
RestartApplications=no
[Tasks]
Name: desktop; Description: "Create a desktop shortcut"
Name: logon; Description: "Start the tray agent when I sign in"
Name: agent; Description: "Install the PowerPilot Windows service for signed-out schedules (enable in Settings)"; Flags: unchecked
[Files]
Source: "{#Bin}\PowerPilot.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#Bin}\PowerPilot.vsix"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#Bin}\Guide.html"; DestDir: "{app}"; Flags: ignoreversion
Source: "LICENSE"; DestDir: "{app}"; Flags: ignoreversion
[Icons]
Name: "{group}\PowerPilot"; Filename: "{app}\PowerPilot.exe"
Name: "{group}\PowerPilot Guide"; Filename: "{app}\Guide.html"
Name: "{autodesktop}\PowerPilot"; Filename: "{app}\PowerPilot.exe"; Tasks: desktop
[Run]
Filename: "{app}\PowerPilot.exe"; Parameters: "--startup"; Tasks: logon; Flags: runasoriginaluser waituntilterminated runhidden
Filename: "{app}\PowerPilot.exe"; Parameters: "--enroll"; Tasks: agent; Flags: waituntilterminated runhidden
Filename: "{sys}\sc.exe"; Parameters: "create PowerPilotAgent binPath= ""\""{app}\PowerPilot.exe\"" --service"" start= auto DisplayName= ""PowerPilot Agent"""; Tasks: agent; Flags: runhidden
Filename: "{sys}\sc.exe"; Parameters: "start PowerPilotAgent"; Tasks: agent; Flags: runhidden
Filename: "{app}\PowerPilot.exe"; Description: "Open PowerPilot"; Flags: postinstall nowait skipifsilent runasoriginaluser
[UninstallRun]
Filename: "{sys}\sc.exe"; Parameters: "stop PowerPilotAgent"; Flags: runhidden; RunOnceId: "Stop"
Filename: "{sys}\sc.exe"; Parameters: "delete PowerPilotAgent"; Flags: runhidden; RunOnceId: "Delete"
Filename: "{app}\PowerPilot.exe"; Parameters: "--cleanup"; Flags: runhidden; RunOnceId: "Clean"
[Registry]
Root: HKLM; Subkey: "SOFTWARE\PowerPilot"; Flags: uninsdeletekey 



