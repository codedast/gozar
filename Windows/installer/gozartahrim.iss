; gozartahrim installer (Inno Setup 6)
; Build:  ISCC.exe installer\gozartahrim.iss
; Input:  publish\win-x64  (dotnet publish output, see installer\build.ps1)

#define AppName "gozartahrim"
#define AppExe "gozartahrim.exe"
#ifndef AppVersion
  #define AppVersion "8.0.3"
#endif

[Setup]
AppId={{6E7C2B1A-3F4D-4C8E-9A51-0D2B7F6E9C41}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher=codedast
AppPublisherURL=https://github.com/codedast/gozartahrim
DefaultDirName={autopf}\{#AppName}
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\publish\installer
OutputBaseFilename={#AppName}-{#AppVersion}-setup
SetupIconFile=..\v2rayN\v2rayN.Windows\Resources\v2rayN.ico
UninstallDisplayIcon={app}\{#AppExe}
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
CloseApplications=force
RestartApplications=no

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "..\publish\win-x64\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{group}\Uninstall {#AppName}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Run]
; Always start the app right after install. It inherits the installer's admin rights,
; so it registers its elevated logon task now: from then on it starts with Windows
; (TUN + kill switch on) and never asks for admin again.
Filename: "{app}\{#AppExe}"; WorkingDir: "{app}"; Flags: nowait runascurrentuser

[UninstallRun]
; Stop the app and its cores
Filename: "{sys}\taskkill.exe"; Parameters: "/F /T /IM {#AppExe}"; Flags: runhidden; RunOnceId: "KillApp"
Filename: "{sys}\taskkill.exe"; Parameters: "/F /IM xray.exe"; Flags: runhidden; RunOnceId: "KillXray"
Filename: "{sys}\taskkill.exe"; Parameters: "/F /IM sing-box.exe"; Flags: runhidden; RunOnceId: "KillSingbox"
; Turn the kill switch off (otherwise the internet stays blocked) and remove the autostart task
Filename: "{sys}\WindowsPowerShell\v1.0\powershell.exe"; \
  Parameters: "-NoProfile -ExecutionPolicy Bypass -Command ""Set-NetFirewallProfile -All -DefaultOutboundAction NotConfigured; Remove-NetFirewallRule -Group 'v2rayN KillSwitch' -ErrorAction SilentlyContinue; Get-ScheduledTask -TaskName 'v2rayNAutoRun_*' -ErrorAction SilentlyContinue | Unregister-ScheduledTask -Confirm:$false"""; \
  Flags: runhidden waituntilterminated; RunOnceId: "Cleanup"
; Remove the old Run registry entry, if any
Filename: "{sys}\WindowsPowerShell\v1.0\powershell.exe"; \
  Parameters: "-NoProfile -Command ""Get-Item 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' | Select-Object -ExpandProperty Property | Where-Object {{ $_ -like 'v2rayNAutoRun_*' } | ForEach-Object {{ Remove-ItemProperty -Path 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name $_ }"""; \
  Flags: runhidden waituntilterminated; RunOnceId: "CleanupRun"

[UninstallDelete]
Type: filesandordirs; Name: "{app}"
