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
; Same AppId as every earlier gozar build: installing this one upgrades them in place.
AppId={{6E7A4C1B-3D9F-4B8E-9A61-5C2F0B7D8E14}
AppName=gozartahrim
AppVerName=gozartahrim {#AppVersion}
AppVersion={#AppVersion}
AppPublisher=gozartahrim
AppPublisherURL=https://t.me/gozartahrim
AppSupportURL=https://t.me/mehrzero
AppUpdatesURL=https://t.me/gozartahrim
AppContact=Telegram @mehrzero
AppComments=gozar - one-tap VPN with kill switch. Support: Telegram @mehrzero
AppCopyright=gozartahrim
VersionInfoCompany=gozartahrim
VersionInfoProductName=gozartahrim
VersionInfoDescription=gozartahrim setup
VersionInfoVersion={#AppVersion}
UninstallDisplayName=gozartahrim (gozar)
UninstallDisplayIcon={app}\gozar.exe
; The folder keeps its earlier name: the elevated startup tasks and the kill switch filters
; point at {app}\gozar.exe, so an upgrade must land in the same place.
DefaultDirName={autopf}\gozar
DisableDirPage=auto
DefaultGroupName=gozartahrim
DisableProgramGroupPage=yes
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
OutputBaseFilename=gozartahrim-{#AppVersion}-win-x64-setup
OutputDir=..\..\dist
SetupIconFile=..\..\gozar-brand-assets-v1\windows\gozar-fa.ico
WizardImageFile=images\wizard-164.bmp,images\wizard-328.bmp
WizardSmallImageFile=images\small-55.bmp,images\small-110.bmp
WizardImageStretch=yes
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
WizardSizePercent=110
ShowLanguageDialog=auto
CloseApplications=force
RestartApplications=no
; Welcome page on (Inno Setup 6 hides it by default): it carries the support ID.
DisableWelcomePage=no
; No click-to-accept license page: GPL-3.0 does not require one (and the English text broke in
; the right-to-left layout). The licenses ship in {app}\licenses.

[Languages]
Name: "fa"; MessagesFile: "Farsi.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[Messages]
fa.WelcomeLabel1=به نصب گذر تحریم خوش آمدید
fa.WelcomeLabel2=این برنامه «گذر» نسخهٔ {#AppVersion} را روی کامپیوتر شما نصب می‌کند.%n%n• اتصال با یک لمس، انتخاب خودکار بهترین سرور%n• حالت TUN برای همهٔ برنامه‌ها و کیل‌سوییچ (جلوگیری از لو رفتن IP)%n• مسیر کمکی تلگرام و یافتن IP تمیز%n%nدسترسی مدیر فقط همین یک بار گرفته می‌شود؛ بعد از آن گذر بدون پرسش با روشن شدن ویندوز اجرا می‌شود.%n%nپشتیبانی در تلگرام: آیدی mehrzero
fa.FinishedHeadingLabel=نصب گذر تحریم تمام شد
fa.FinishedLabel=گذر نصب شد و با هر بار روشن شدن ویندوز، کنار ساعت اجرا می‌شود.%n%nبرای شروع، لینک اشتراک خود را در گذر اضافه کنید و «اتصال» را بزنید.%n%nسؤال یا مشکل؟ در تلگرام به آیدی mehrzero پیام دهید.
en.WelcomeLabel1=Welcome to gozartahrim setup
en.WelcomeLabel2=This installs gozar {#AppVersion} on your computer.%n%n• One-tap connect, automatic best server%n• TUN mode for all apps, with a kill switch (your IP never leaks)%n• Telegram helper route and clean IP finder%n%nAdministrator rights are asked only this once; afterwards gozar starts with Windows without asking.%n%nSupport on Telegram: @mehrzero
en.FinishedHeadingLabel=gozartahrim is installed
en.FinishedLabel=gozar is installed and starts next to the clock every time Windows starts.%n%nTo begin, add your subscription link in gozar and press Connect.%n%nQuestions or problems? Message @mehrzero on Telegram.

[CustomMessages]
fa.SupportLink=پشتیبانی در تلگرام - آیدی mehrzero
fa.ChannelLink=کانال گذر تحریم در تلگرام
fa.OpenSupport=باز کردن پشتیبانی تلگرام - آیدی mehrzero
en.SupportLink=Support on Telegram (@mehrzero)
en.ChannelLink=gozartahrim channel on Telegram
en.OpenSupport=Open Telegram support (@mehrzero)

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[InstallDelete]
; Shortcuts of earlier builds (named "gozar"), replaced by the gozartahrim ones below.
Type: files; Name: "{autoprograms}\gozar.lnk"
Type: files; Name: "{autodesktop}\gozar.lnk"

[Icons]
Name: "{autoprograms}\gozartahrim\gozartahrim"; Filename: "{app}\gozar.exe"
Name: "{autoprograms}\gozartahrim\{cm:SupportLink}"; Filename: "https://t.me/mehrzero"
Name: "{autoprograms}\gozartahrim\{cm:ChannelLink}"; Filename: "https://t.me/gozartahrim"
Name: "{autoprograms}\gozartahrim\{cm:UninstallProgram,gozartahrim}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\gozartahrim"; Filename: "{app}\gozar.exe"

[Run]
; Owner decision: gozar runs at every Windows start by default. The app registers it through its
; own startup setting, so the user can turn it off later in gozar settings.
Filename: "{app}\gozar.exe"; Parameters: "--enable-autorun"; Flags: runhidden waituntilterminated
Filename: "{app}\gozar.exe"; Description: "{cm:LaunchProgram,gozartahrim}"; Flags: nowait postinstall skipifsilent
Filename: "https://t.me/mehrzero"; Description: "{cm:OpenSupport}"; Flags: shellexec nowait postinstall skipifsilent unchecked

[UninstallRun]
Filename: "{app}\gozar.exe"; Parameters: "--disable-autorun"; Flags: runhidden waituntilterminated; RunOnceId: "gozarDisableAutorun"

[UninstallDelete]
Type: filesandordirs; Name: "{app}\binConfigs"
Type: filesandordirs; Name: "{app}\guiLogs"
Type: filesandordirs; Name: "{app}\guiTemps"

[Code]
{ Kill switch: its WFP filters are persistent (they survive restarts), so removing gozar must
  always take them away, whatever state the settings file says. --release-killswitch is safe to
  run when nothing is installed. The uninstaller is elevated. }
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Code: Integer;
begin
  if CurUninstallStep = usUninstall then
  begin
    Exec(ExpandConstant('{app}\gozar.exe'), '--release-killswitch', '', SW_HIDE, ewWaitUntilTerminated, Code);
    { Close gozar and its cores from this install folder (a portable copy elsewhere is left alone),
      otherwise their files stay locked and the app keeps running after uninstall. }
    Exec(ExpandConstant('{sys}\WindowsPowerShell\v1.0\powershell.exe'),
      '-NoProfile -NonInteractive -Command "Get-Process gozar,xray,sing-box -ErrorAction SilentlyContinue | Where-Object { $_.Path -like ''' +
      ExpandConstant('{app}') + '\*'' } | Stop-Process -Force; Start-Sleep -Milliseconds 800"',
      '', SW_HIDE, ewWaitUntilTerminated, Code);
  end;
end;
