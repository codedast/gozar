; gozar | گذر — Windows installer (Inno Setup 6, free for commercial use).
; Built by scripts/build-windows-release.ps1, which passes /DAppVersion and /DSourceDir.
;
; Owner decision: TUN + kill switch by default, with administrator rights granted ONCE here.
; The installer runs elevated, installs to Program Files and registers two elevated tasks
; (logon: start hidden and reconnect; on demand: open the window). gozar then always runs with
; admin rights (so it can write its settings next to gozar.exe) and never shows UAC again.

#ifndef AppVersion
  #define AppVersion "0.0.0"
#endif
#ifndef SourceDir
  #error SourceDir is required
#endif

[Setup]
AppId={{6E7A4C1B-3D9F-4B8E-9A61-5C2F0B7D8E14}
AppName=gozar
AppVerName=gozar {#AppVersion}
AppVersion={#AppVersion}
AppPublisher=gozartahrim
AppSupportURL=https://t.me/gozartahrimbot
DefaultDirName={autopf}\gozar
DefaultGroupName=gozar
DisableProgramGroupPage=yes
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
OutputBaseFilename=gozar-{#AppVersion}-win-x64-setup
OutputDir=..\..\dist
SetupIconFile=..\..\gozar-brand-assets-v1\windows\gozar-en.ico
UninstallDisplayIcon={app}\gozar.exe
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
CloseApplications=force
LicenseFile=..\LICENSE

[Languages]
Name: "fa"; MessagesFile: "Farsi.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\gozar"; Filename: "{app}\gozar.exe"
Name: "{autodesktop}\gozar"; Filename: "{app}\gozar.exe"

[Run]
; Owner decision: gozar runs at every Windows start by default. The app registers it through its
; own startup setting, so the user can turn it off later in gozar settings.
Filename: "{app}\gozar.exe"; Parameters: "--enable-autorun"; Flags: runhidden waituntilterminated
Filename: "{app}\gozar.exe"; Description: "{cm:LaunchProgram,gozar}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "{app}\gozar.exe"; Parameters: "--disable-autorun"; Flags: runhidden waituntilterminated; RunOnceId: "gozarDisableAutorun"

[UninstallDelete]
Type: filesandordirs; Name: "{app}\binConfigs"
Type: filesandordirs; Name: "{app}\guiLogs"
Type: filesandordirs; Name: "{app}\guiTemps"

[Code]
{ Kill switch: if gozar left Windows Firewall blocking the internet (crash, or Windows restarted
  while connected), give the internet back before removing gozar (the uninstaller is elevated). }
function KillSwitchEngaged(): Boolean;
var
  S: AnsiString;
begin
  Result := LoadStringFromFile(ExpandConstant('{app}\guiConfigs\gozar_settings.json'), S)
    and (Pos('"KillSwitchEngaged":true', S) > 0);
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Code: Integer;
begin
  if (CurUninstallStep = usUninstall) and KillSwitchEngaged() then
    Exec(ExpandConstant('{app}\gozar.exe'), '--release-killswitch', '', SW_HIDE, ewWaitUntilTerminated, Code);
end;
