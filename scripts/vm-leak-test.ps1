# gozar leak test — run INSIDE the test VM, elevated, while gozar is connected in TUN mode.
#
# Captures every packet on the VM's physical NIC with pktmon (built into Windows) while generating
# traffic, then lists every remote address that was contacted. Allowed: the gozar server(s) (whatever
# xray.exe / sing-box.exe are connected to) and the local network (VirtualBox NAT 10.0.2.0/24, DHCP,
# multicast/broadcast). Anything else is a LEAK: it left the machine outside the tunnel.
#
#   vm-leak-test.ps1 -Phase connected   # normal use: DNS, HTTP(S), ICMP, UDP, IPv6 attempts
#   vm-leak-test.ps1 -Phase corekilled  # kills sing-box/xray, generates traffic: nothing may leave
#   vm-leak-test.ps1 -Phase boot        # analyses the boot capture started by the boot task
#   vm-leak-test.ps1 -InstallBootCapture  # registers a SYSTEM startup task that captures from boot
param(
    [ValidateSet("connected", "corekilled", "boot")] [string]$Phase = "connected",
    [switch]$InstallBootCapture,
    [string]$Out = "C:\gozar-leaktest"
)
$ErrorActionPreference = "Continue"  # native pktmon writes to stderr when nothing is running
New-Item -ItemType Directory -Force $Out | Out-Null

function Get-PhysicalNicComponentId {
    # pktmon component id of the VM's real network adapter (not wintun / loopback).
    $list = pktmon list 2>&1 | Out-String
    $m = [regex]::Matches($list, '(?m)^\s*(\d+)\s+\S+\s+(.*(Intel|PRO/1000|Ethernet|Red Hat|VirtIO).*)$')
    foreach ($x in $m) { if ($x.Groups[2].Value -notmatch 'wintun|singbox|Loopback|WAN Miniport') { return $x.Groups[1].Value } }
    throw "physical NIC not found in 'pktmon list':`n$list"
}

function Start-Capture([string]$name) {
    pktmon stop 2>&1 | Out-Null
    $id = Get-PhysicalNicComponentId
    pktmon start --capture --comp $id --pkt-size 0 --file-name (Join-Path $Out "$name.etl") | Out-Null
}

function Stop-Capture([string]$name) {
    pktmon stop | Out-Null
    pktmon etl2txt (Join-Path $Out "$name.etl") --out (Join-Path $Out "$name.txt") | Out-Null
    return Join-Path $Out "$name.txt"
}

function Get-CoreRemoteIps {
    $ids = Get-Process xray, sing-box -ErrorAction SilentlyContinue | ForEach-Object Id
    $tcp = Get-NetTCPConnection -ErrorAction SilentlyContinue | Where-Object { $ids -contains $_.OwningProcess } | ForEach-Object RemoteAddress
    return @($tcp | Where-Object { $_ -and $_ -notin '0.0.0.0', '::', '127.0.0.1', '::1' } | Sort-Object -Unique)
}

function Test-IsLocal([string]$ip) {
    return $ip -like '10.0.2.*' -or $ip -like '127.*' -or $ip -like '169.254.*' -or $ip -like '224.*' -or
           $ip -like '239.*' -or $ip -eq '255.255.255.255' -or $ip -eq '0.0.0.0' -or $ip -like 'fe80:*' -or $ip -like 'ff0*' -or
           $ip -like '172.18.0.*' -or $ip -like 'fd17:*'   # sing-box TUN range; VirtualBox NAT IPv6 ULA
}

function Get-Destinations([string]$txt) {
    # pktmon text lines contain "a.b.c.d.port > e.f.g.h.port" (IPv4) or "[v6].port > [v6].port".
    $dst = @{}
    foreach ($line in Get-Content $txt) {
        foreach ($m in [regex]::Matches($line, '(\d{1,3}(?:\.\d{1,3}){3})(?:\.(\d+))?\s+>\s+(\d{1,3}(?:\.\d{1,3}){3})(?:\.(\d+))?')) {
            $src = $m.Groups[1].Value; $dip = $m.Groups[3].Value; $dport = $m.Groups[4].Value
            # Only what the VM SENDS counts: inbound packets (e.g. the NAT retransmitting FIN for a connection
            # the kill switch reset) carry nothing out of the machine.
            if ($src -notlike '10.0.2.*') { continue }
            $remote = if ($src -like '10.0.2.*') { $dip } else { $src }
            $port = if ($src -like '10.0.2.*') { $dport } else { $m.Groups[2].Value }
            # DNS to the LAN resolver (VirtualBox NAT 10.0.2.3, a home router) is a leak too: it forwards to the ISP.
            if (-not (Test-IsLocal $remote) -or $port -eq '53') { $dst["$remote"] = @(@($dst["$remote"]) + @($port) | Where-Object { $_ } | Sort-Object -Unique) }
        }
        foreach ($m in [regex]::Matches($line, '([0-9a-f:]{3,})\.(\d+)\s+>\s+([0-9a-f:]{3,})\.(\d+)')) {
            $remote = $m.Groups[3].Value
            if (-not (Test-IsLocal $remote)) { $dst["$remote"] = @(@($dst["$remote"]) + @($m.Groups[4].Value) | Where-Object { $_ } | Sort-Object -Unique) }
        }
    }
    return $dst
}

function Start-OwnerSampler {
    # Records which process owns each TCP connection (every 0.5 s) so leaks can be attributed.
    Start-Job -ScriptBlock {
        param($file)
        $seen = @{}
        while ($true) {
            Get-NetTCPConnection -ErrorAction SilentlyContinue | Where-Object { $_.RemoteAddress -notin '0.0.0.0', '::', '127.0.0.1', '::1' } | ForEach-Object {
                $k = "$($_.RemoteAddress)"
                if (-not $seen.ContainsKey($k)) {
                    $seen[$k] = (Get-Process -Id $_.OwningProcess -ErrorAction SilentlyContinue).Name
                    "$k=$($seen[$k])" | Add-Content $file
                }
            }
            Start-Sleep -Milliseconds 500
        }
    } -ArgumentList (Join-Path $Out "owners.txt")
}

function Invoke-Traffic {
    $results = [ordered]@{}
    $rand = [guid]::NewGuid().ToString('N').Substring(0, 10)
    # 1) system DNS for names nobody has looked up before (a DNS leak would show these on the NIC)
    1..10 | ForEach-Object { try { Resolve-DnsName "leak$_-$rand.example.com" -DnsOnly -QuickTimeout -ErrorAction Stop | Out-Null } catch {} }
    try { Resolve-DnsName "www.wikipedia.org" -DnsOnly -ErrorAction Stop | Out-Null; $results.dns = "ok" } catch { $results.dns = "fail" }
    # 2) DNS straight to public resolvers (apps that ignore the system DNS)
    foreach ($r in '8.8.8.8', '1.1.1.1', '9.9.9.9') { try { Resolve-DnsName "direct-$rand.example.com" -Server $r -DnsOnly -QuickTimeout -ErrorAction Stop | Out-Null } catch {} }
    # 3) HTTPS / HTTP and the egress IP seen by the internet
    try { $t = (Invoke-WebRequest https://www.cloudflare.com/cdn-cgi/trace -UseBasicParsing -TimeoutSec 15).Content; $results.egress = (($t -split "`n") | Where-Object { $_ -match '^(ip|loc)=' }) -join ' ' } catch { $results.egress = "fail: $($_.Exception.Message)" }
    foreach ($u in 'https://www.google.com', 'http://neverssl.com', 'https://api.ipify.org') { try { Invoke-WebRequest $u -UseBasicParsing -TimeoutSec 10 | Out-Null } catch {} }
    # 4) ICMP and raw UDP (games/VoIP style)
    Test-Connection 1.1.1.1 -Count 2 -Quiet -ErrorAction SilentlyContinue | Out-Null
    try { $u = [System.Net.Sockets.UdpClient]::new(); $b = [byte[]](1..32); $u.Send($b, $b.Length, '1.0.0.1', 3478) | Out-Null; $u.Send($b, $b.Length, '8.8.4.4', 443) | Out-Null; $u.Close() } catch {}
    # 5) IPv6 (must go through the tunnel or nowhere)
    try { Invoke-WebRequest 'https://[2606:4700:4700::1111]/cdn-cgi/trace' -UseBasicParsing -TimeoutSec 8 | Out-Null; $results.ipv6 = "reachable" } catch { $results.ipv6 = "no ipv6 route" }
    # 6) NTP / time sync and NetBIOS-ish noise that Windows sends by itself
    w32tm /resync /nowait 2>&1 | Out-Null
    return $results
}

if ($InstallBootCapture) {
    # Starts as SYSTEM at boot, before anyone logs in and before gozar starts: the whole boot is recorded.
    $action = New-ScheduledTaskAction -Execute "powershell.exe" -Argument "-NoProfile -ExecutionPolicy Bypass -Command `"pktmon stop; `$l=pktmon list|Out-String; `$m=[regex]::Matches(`$l,'(?m)^\s*(\d+)\s+\S+\s+(.*(Intel|PRO/1000|Ethernet).*)`$')|?{`$_.Groups[2].Value -notmatch 'wintun|singbox|Loopback|WAN Miniport'}|select -First 1; pktmon start --capture --comp `$m.Groups[1].Value --pkt-size 0 --file-name '$Out\boot.etl'`""
    $trigger = New-ScheduledTaskTrigger -AtStartup
    Register-ScheduledTask -TaskName "gozar-leaktest-bootcapture" -Action $action -Trigger $trigger -User "SYSTEM" -RunLevel Highest -Force | Out-Null
    "boot capture task registered; reboot, wait ~3 minutes after login, then run -Phase boot"
    return
}

$wfp = @{}
$report = [ordered]@{ phase = $Phase; time = (Get-Date).ToString("s") }
$report.firewall = (Get-NetFirewallProfile | ForEach-Object { "$($_.Name)=$($_.Enabled)/$($_.DefaultOutboundAction)" }) -join ' '
$report.killswitchWfpFilters = ([regex]::Matches((netsh wfp show filters file=- 2>$null | Out-String), '6e7a4c1b')).Count

if ($Phase -eq "boot") {
    pktmon stop | Out-Null
    pktmon etl2txt (Join-Path $Out "boot.etl") --out (Join-Path $Out "boot.txt") | Out-Null
    $txt = Join-Path $Out "boot.txt"
    $servers = Get-CoreRemoteIps
} else {
    $servers = Get-CoreRemoteIps
    Remove-Item (Join-Path $Out "owners.txt") -ErrorAction SilentlyContinue
    $sampler = Start-OwnerSampler
    # Windows Firewall audit: event 5156 names the program behind every allowed connection (TCP and UDP).
    auditpol /set /subcategory:"Filtering Platform Connection" /success:enable | Out-Null
    $auditFrom = Get-Date
    Start-Capture $Phase
    if ($Phase -eq "corekilled") {
        Get-Process sing-box, xray -ErrorAction SilentlyContinue | Stop-Process -Force
        Start-Sleep 2
        $report.tunAdapter = [bool](Get-NetAdapter -Name singbox_tun -ErrorAction SilentlyContinue)
    }
    $report.traffic = Invoke-Traffic
    Start-Sleep 3
    $txt = Stop-Capture $Phase
    Stop-Job $sampler -ErrorAction SilentlyContinue; Remove-Job $sampler -Force -ErrorAction SilentlyContinue
    Get-WinEvent -FilterHashtable @{ LogName = 'Security'; Id = 5156; StartTime = $auditFrom } -ErrorAction SilentlyContinue | ForEach-Object {
        $x = [xml]$_.ToXml(); $d = @{}; $x.Event.EventData.Data | ForEach-Object { $d[$_.Name] = $_.'#text' }
        if ($d.Direction -eq '%%14593') { $wfp["$($d.DestAddress)"] = (Split-Path $d.Application -Leaf) }   # outbound
    }
    auditpol /set /subcategory:"Filtering Platform Connection" /success:disable | Out-Null
}

$dst = Get-Destinations $txt
# All servers of the subscription count as "the VPN server" (Auto mode tests every one of them):
# every address the cores talked to, plus every address a server host name resolves to.
$owners = @{}
if (Test-Path (Join-Path $Out "owners.txt")) { Get-Content (Join-Path $Out "owners.txt") | ForEach-Object { $k, $v = $_ -split '=', 2; $owners[$k] = $v } }
# The cores (and gozar itself: subscription refresh, Telegram helper) are the only programs the kill
# switch lets out; WFP audit 5156 says which program made each connection, including UDP DNS.
$coreApps = 'xray.exe', 'sing-box.exe', 'gozar.exe'
$servers = @($servers) + @($owners.Keys | Where-Object { $owners[$_] -in 'xray', 'sing-box', 'gozar' }) +
           @($wfp.Keys | Where-Object { $wfp[$_] -in $coreApps }) | Sort-Object -Unique
$report.serverIps = $servers -join ' '
$leaks = @($dst.Keys | Where-Object { $_ -notin $servers })
$report.contacted = ($dst.Keys | ForEach-Object { "$_ [$($dst[$_] -join ',')]" }) -join '; '
$report.leaks = if ($leaks.Count) { ($leaks | ForEach-Object { $who = if ($wfp -and $wfp[$_]) { $wfp[$_] } elseif ($owners[$_]) { $owners[$_] } else { 'unknown' }; "$_ port=$($dst[$_] -join ',') process=$who" }) -join '; ' } else { "none" }
$report.verdict = if ($leaks.Count -eq 0) { "PASS: nothing left the VM outside the tunnel" } else { "FAIL: $($leaks.Count) address(es) reached outside the tunnel" }
$report | ConvertTo-Json -Depth 4 | Tee-Object (Join-Path $Out "report-$Phase.json")
