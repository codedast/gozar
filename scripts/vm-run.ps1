# Runs a PowerShell script elevated inside the gozar test VM and prints its output.
#   vm-run.ps1 -Script <path-to-local-ps1> [-TimeoutSec 600]
# Mechanism: the script is placed in the shared folder, copied to C:\gozar-test\cmd.ps1 by a
# non-elevated guestcontrol call, then the pre-registered elevated task "gozar-test-agent" runs it
# and writes C:\gozar-test\out.txt (registered once by bootstrap.ps1 with the owner's UAC approval).
param([Parameter(Mandatory)][string]$Script, [int]$TimeoutSec = 600, [string]$Vm = "gozar-test-win11")
$vb = "C:\Program Files\Oracle\VirtualBox\VBoxManage.exe"
$pw = ((Get-Content E:\gozar-vm\vm-credentials.txt | Select-String '^password:') -replace '^password:\s*', '').Trim()
function GuestCmd([string]$cmdline) {
    & $vb guestcontrol $Vm run "--username=tester" "--password=$pw" --wait-stdout --wait-stderr "--exe=C:\Windows\System32\cmd.exe" -- /c $cmdline 2>&1
}
Copy-Item $Script E:\gozar-vm\share\cmd.ps1 -Force
GuestCmd "copy /y \\VBoxSvr\share\cmd.ps1 C:\gozar-test\cmd.ps1 >nul & del C:\gozar-test\out.txt 2>nul & schtasks /run /tn gozar-test-agent >nul" | Out-Null
$deadline = (Get-Date).AddSeconds($TimeoutSec)
do {
    Start-Sleep 3
    $out = GuestCmd "type C:\gozar-test\out.txt 2>nul"
    $text = ($out | Out-String)
} until ($text -match '=== end' -or (Get-Date) -gt $deadline)
$text
