# Builds the gozar Windows release: self-contained x64 app + only the cores gozar uses,
# license notices, a portable zip and (optionally) the Inno Setup installer.
#   scripts\build-windows-release.ps1 [-NoInstaller]
param([switch]$NoInstaller)
$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot -Parent
[xml]$props = Get-Content "$root\windows\v2rayN\Directory.Build.props"
$version = ($props.Project.PropertyGroup | Where-Object { $_.Version } | Select-Object -First 1).Version
$dist = "$root\dist"
$app = "$dist\gozar-$version-win-x64"
$cores = "$root\upstream\v2rayN-core-bin\v2rayN-windows-64\bin"

if (Test-Path $app) { Remove-Item $app -Recurse -Force }
New-Item -ItemType Directory -Force $app | Out-Null

Write-Host "== publish gozar $version"
dotnet publish "$root\windows\v2rayN\v2rayN\v2rayN.csproj" -c Release -r win-x64 -p:SelfContained=true -o $app | Out-Host
if ($LASTEXITCODE -ne 0) { throw "publish failed" }
Get-ChildItem $app -Filter *.pdb | Remove-Item

Write-Host "== cores (only what gozar uses: Xray, sing-box for TUN, geo data)"
New-Item -ItemType Directory -Force "$app\bin\xray", "$app\bin\sing_box", "$app\bin\srss" | Out-Null
Copy-Item "$cores\xray\*" "$app\bin\xray\"
Copy-Item "$cores\sing_box\sing-box.exe" "$app\bin\sing_box\"
Copy-Item "$cores\geoip.dat", "$cores\geosite.dat", "$cores\geoip-only-cn-private.dat" "$app\bin\"
Copy-Item "$cores\srss\*" "$app\bin\srss\"
Copy-Item "$root\windows\gozar-assets\srss\*.srs" "$app\bin\srss\"

Write-Host "== licenses (GPL-3.0 distribution: source is offered to every customer)"
$lic = "$app\licenses"
New-Item -ItemType Directory -Force $lic | Out-Null
Copy-Item "$root\windows\LICENSE" "$lic\gozar-v2rayN-GPL-3.0.txt"
Copy-Item "$root\third_party\vazirmatn\OFL.txt" "$lic\Vazirmatn-OFL.txt"
Copy-Item "$root\upstream\tg-ws-proxy\LICENSE" "$lic\tg-ws-proxy-MIT.txt"
@"
gozar | Ú¯Ø°Ø± $version â€” third-party components
- gozar is a modified version of v2rayN (https://github.com/2dust/v2rayN), GPL-3.0.
  The complete corresponding source code is available to every user on request
  from support: https://t.me/gozartahrimbot
- Xray-core (https://github.com/XTLS/Xray-core), MPL-2.0
- sing-box (https://github.com/SagerNet/sing-box), GPL-3.0-or-later
- Vazirmatn font (https://github.com/rastikerdar/vazirmatn), SIL OFL 1.1
- Telegram helper route protocol based on tg-ws-proxy (https://github.com/Flowseal/tg-ws-proxy), MIT
- Geo data: Loyalsoldier/v2fly geosite/geoip, SagerNet sing-geoip/sing-geosite rule sets
"@ | Set-Content -Encoding utf8 "$lic\THIRD-PARTY-NOTICES.txt"

Write-Host "== support guide (both editions)"
@"
گذر تحریم | gozartahrim — نسخهٔ $version

پشتیبانی در تلگرام: @mehrzero   (https://t.me/mehrzero)
کانال: @gozartahrim   (https://t.me/gozartahrim)
خرید و تمدید: @gozartahrimbot

نسخهٔ قابل‌حمل (portable):
1. پوشه را در جایی مثل Documents یا Desktop باز کنید (نه داخل Program Files).
2. gozar.exe را اجرا کنید. بار اول ویندوز اجازهٔ مدیر می‌خواهد (برای حالت TUN و کیل‌سوییچ)؛
   بعد از آن دیگر نمی‌پرسد.
3. لینک اشتراک را اضافه کنید و «اتصال» را بزنید.
پیش از پاک کردن پوشه، در گذر «تنظیمات › خروج از گذر» را بزنید تا اینترنت عادی برگردد.
برای نصب کامل (اجرای خودکار با ویندوز) از فایل setup استفاده کنید.

Support on Telegram: @mehrzero (https://t.me/mehrzero)
Portable: unzip outside Program Files, run gozar.exe (Windows asks for admin once, for TUN and
the kill switch), add your subscription link, press Connect. Before deleting the folder, use
Settings > Exit gozar so the normal internet comes back.
"@ | Set-Content -Encoding utf8 "$app\README-gozartahrim.txt"

Write-Host "== portable zip"
$zip = "$dist\gozartahrim-$version-win-x64-portable.zip"
if (Test-Path $zip) { Remove-Item $zip }
# One top folder inside the zip, so unzipping never scatters files.
$stage = "$dist\_portable"
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
New-Item -ItemType Directory -Force "$stage\gozartahrim" | Out-Null
Copy-Item "$app\*" "$stage\gozartahrim\" -Recurse
Compress-Archive -Path "$stage\gozartahrim" -DestinationPath $zip -CompressionLevel Optimal
Remove-Item $stage -Recurse -Force

if (-not $NoInstaller) {
    Write-Host "== installer"
    & "C:\Android\InnoSetup6\ISCC.exe" "/DAppVersion=$version" "/DSourceDir=$app" "$root\windows\installer\gozar.iss" | Out-Host
    if ($LASTEXITCODE -ne 0) { throw "installer build failed" }
}

Write-Host "== checksums"
Get-ChildItem $dist -File -Filter "gozartahrim-$version-*" | ForEach-Object {
    "{0}  {1}" -f (Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant(), $_.Name
} | Set-Content -Encoding ascii "$dist\gozartahrim-$version-SHA256SUMS.txt"

Write-Host "== result"
Get-ChildItem $dist -File | Select-Object Name, @{n = "MB"; e = { [math]::Round($_.Length / 1MB, 1) } } | Format-Table | Out-Host
"{0:N1} MB unpacked" -f ((Get-ChildItem $app -Recurse | Measure-Object Length -Sum).Sum / 1MB)
