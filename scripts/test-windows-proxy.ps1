# End-to-end test of gozar System Proxy mode on this PC. Runs in the foreground and always
# puts the user's original Windows proxy back in the finally block.
param([string]$AppDir)
[Console]::OutputEncoding = [Text.Encoding]::UTF8
$ErrorActionPreference = "Stop"
$U = Join-Path $PSScriptRoot "uia.ps1"
$key = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Internet Settings"
function Proxy { $p = Get-ItemProperty $key; "{0} enable={1}" -f $p.ProxyServer, $p.ProxyEnable }
function Texts { & $U -Action dump | ForEach-Object { ($_ -split "`t", 2)[1] } }
function Listening($port) { [bool](netstat -ano | Select-String "127.0.0.1:$port\s+0.0.0.0:0\s+LISTENING") }
function Egress($port) { (curl.exe -s -m 20 -x "http://127.0.0.1:$port" https://ipinfo.io/country) }

$orig = Get-ItemProperty $key
$before = Proxy
"before: $before"
try {
    Start-Process (Join-Path $AppDir "gozar.exe") -WorkingDirectory $AppDir
    Start-Sleep 9

    # 1) port is shown
    $t = Texts
    "port label: " + (($t | Where-Object { $_ -like "*127.0.0.1:*" }) -join " | ")

    # 2) change port to 20818 and back
    & $U -Action click -Name "تغییر پورت" | Out-Null; Start-Sleep 1
    & $U -Action type -Value "20818" | Out-Null
    & $U -Action click -Name "ذخیره" | Out-Null; Start-Sleep 6
    "after change: label=" + ((Texts | Where-Object { $_ -like "*127.0.0.1:*" }) -join " | ") + " listen20818=$(Listening 20818) listen20808=$(Listening 20808) egress=$(Egress 20818)"
    & $U -Action click -Name "تغییر پورت" | Out-Null; Start-Sleep 1
    & $U -Action type -Value "20808" | Out-Null
    & $U -Action click -Name "ذخیره" | Out-Null; Start-Sleep 6
    "restored port: listen20808=$(Listening 20808) listen20818=$(Listening 20818)"

    # 3) connect in System Proxy mode
    & $U -Action click -Name "پراکسی سیستم" | Out-Null; Start-Sleep 1
    & $U -Action click -Name "اتصال" | Out-Null; Start-Sleep 9
    "connected proxy: $(Proxy)"
    "status: " + ((Texts | Where-Object { $_ -match "متصل|تأخیر|پینگ|قطع|برقرار" }) -join " | ")
    "egress via gozar: $(Egress 20808)"

    # 4) disconnect
    & $U -Action click -Name "قطع اتصال" | Out-Null; Start-Sleep 4
    "after disconnect: $(Proxy)"
    "status: " + ((Texts | Where-Object { $_ -match "متصل|قطع" }) -join " | ")
}
catch { "ERROR: $($_.Exception.Message)" }
finally {
    # Restore exactly what the user had before the test (server text and on/off flag).
    $p = Get-ItemProperty $key
    if ($p.ProxyServer -ne $orig.ProxyServer -or $p.ProxyEnable -ne $orig.ProxyEnable) {
        Set-ItemProperty $key ProxyEnable $orig.ProxyEnable
        if ($null -ne $orig.ProxyServer) { Set-ItemProperty $key ProxyServer $orig.ProxyServer }
        "SAFETY RESTORE applied (was $($p.ProxyServer) enable=$($p.ProxyEnable))"
    }
    "final: $(Proxy)"
}
