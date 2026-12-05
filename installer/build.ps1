# Builds publish\win-x64 and the setup exe in publish\installer
$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot -Parent
Set-Location $root

$out = "publish\win-x64"
if (Test-Path $out) { Remove-Item $out -Recurse -Force }

dotnet publish v2rayN\v2rayN.Windows\v2rayN.Windows.csproj -c Release -r win-x64 `
    -p:SelfContained=true -p:EnableWindowsTargeting=true -o $out
dotnet publish v2rayN\AmazTool\AmazTool.csproj -c Release -r win-x64 `
    -p:SelfContained=true -p:PublishTrimmed=true -o $out

$version = ([xml](Get-Content v2rayN\Directory.Build.props)).Project.PropertyGroup.Version | Select-Object -First 1

$iscc = @(
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
    "$env:ProgramFiles\Inno Setup 6\ISCC.exe",
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe",
    "C:\Android\InnoSetup6\ISCC.exe"
) | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { throw "Inno Setup 6 not found. Install it: winget install JRSoftware.InnoSetup" }

& $iscc "/DAppVersion=$version" installer\gozartahrim.iss
