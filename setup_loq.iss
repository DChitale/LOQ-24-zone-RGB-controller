; setup.iss
; Inno Setup Script for LOQ RGB Controller
; To compile: Download Inno Setup (https://jrsoftware.org/isinfo.php), open this file, and press Build.

#define AppName "LOQ RGB Controller"
#define AppGuid "C151B124-DF9C-43EE-8975-CE4E37A47D4C"
#define AppVersion "4.1.0"
#define AppPublisher "DChitale"
#define AppExeName "RGBController.exe"

[Setup]
; Unique AppId (randomly generated GUID)
AppId={{{#AppGuid}}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher={#AppPublisher}
DefaultDirName={autopf}\{#AppName}
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
; Output folder and setup file name
OutputDir=.
OutputBaseFilename=LOQ_RGB_Controller_Setup
SetupIconFile=RGBController\Assets\AppIcon.ico
Compression=lzma
SolidCompression=yes
WizardStyle=modern
ArchitecturesInstallIn64BitMode=x64compatible
Uninstallable=yes
UninstallDisplayIcon={app}\{#AppExeName}
UninstallFilesDir={app}\uninstall
; Wait for the application to exit, including when it is in the system tray.
AppMutex=Global\LOQ-RGB-Controller-SingleInstance-Mutex
CloseApplications=yes
UninstallLogging=yes

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
; Packages the entire compiled output including net8.0 self-contained libraries, dlls, and assets
Source: "RGBController\bin\Release\net8.0-windows10.0.19041.0\win-x64\*"; DestDir: "{app}"; Flags: recursesubdirs createallsubdirs ignoreversion uninsrestartdelete

[Icons]
Name: "{group}\{#AppName}"; Filename: "{app}\{#AppExeName}"
Name: "{group}\{cm:UninstallProgram,{#AppName}}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExeName}"; Tasks: desktopicon

[Run]
; The app manifest requires administrator privileges for lighting control.
Filename: "{app}\{#AppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(AppName, '&', '&&')}}"; Flags: nowait postinstall runascurrentuser skipifsilent

[UninstallRun]
; Remove the scheduled task created by the app
Filename: "schtasks"; Parameters: "/delete /tn ""SetWindowsLightingOnTop"" /f"; Flags: runhidden; RunOnceId: "RemoveScheduledTask"
; Remove the app startup task and the legacy Registry Run entry
Filename: "schtasks"; Parameters: "/delete /tn ""LOQ RGB Controller"" /f"; Flags: runhidden; RunOnceId: "RemoveLaunchTask"
Filename: "reg"; Parameters: "delete ""HKCU\SOFTWARE\Microsoft\Windows\CurrentVersion\Run"" /v ""LOQ RGB Controller"" /f"; Flags: runhidden; RunOnceId: "RemoveRunKey"
; Additional app-owned files from older versions.
[UninstallDelete]
Type: files; Name: "{app}\mscordaccore_amd64_amd64_8.0.2826.26413.dll"
Type: filesandordirs; Name: "{userappdata}\LightingControl"
Type: files; Name: "{userappdata}\SetWindowsLightingOnTop.ps1"
Type: dirifempty; Name: "{app}\Assets"
Type: dirifempty; Name: "{app}"

[Code]
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  LegacyLog, LegacyExe: String;
  Contents: AnsiString;
begin
  if CurUninstallStep <> usPostUninstall then
    Exit;

  { Older builds placed their uninstaller in the app root. Verify the
    install ID before deleting the pair, since the directory is configurable. }
  LegacyLog := ExpandConstant('{app}\unins000.dat');
  if LoadStringFromFile(LegacyLog, Contents) and
    (Pos('Inno Setup Uninstall Log', Copy(Contents, 1, 256)) = 1) and
    (Pos('{#AppGuid}', Copy(Contents, 1, 256)) > 0) then
  begin
    LegacyExe := ExpandConstant('{app}\unins000.exe');
    if (not FileExists(LegacyExe)) or DeleteFile(LegacyExe) then
      DeleteFile(LegacyLog);
  end;
  RemoveDir(ExpandConstant('{app}'));
end;
