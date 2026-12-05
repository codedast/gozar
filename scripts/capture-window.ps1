# Captures a single top-level window (by process name and title) to PNG using PrintWindow,
# so only that app is recorded, not the rest of the user's screen.
param([string]$Process = "gozar", [string]$TitleLike = "gozar", [string]$Out = "shot.png")
Add-Type -AssemblyName System.Drawing
Add-Type @"
using System; using System.Runtime.InteropServices; using System.Text;
public static class W {
  public delegate bool EnumProc(IntPtr h, IntPtr p);
  [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc f, IntPtr p);
  [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
  [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
  [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr hdc, uint f);
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
}
"@
$pids = (Get-Process -Name $Process -ErrorAction Stop).Id
$found = [IntPtr]::Zero
[W]::EnumWindows({ param($h, $p)
  $wp = 0; [void][W]::GetWindowThreadProcessId($h, [ref]$wp)
  if ($pids -contains $wp -and [W]::IsWindowVisible($h)) {
    $sb = New-Object System.Text.StringBuilder 256; [void][W]::GetWindowText($h, $sb, 256)
    if ($sb.ToString() -like "*$TitleLike*") { $script:found = $h; return $false }
  }
  return $true }, [IntPtr]::Zero) | Out-Null
if ($found -eq [IntPtr]::Zero) { Write-Error "window not found"; exit 1 }
$r = New-Object W+RECT; [void][W]::GetWindowRect($found, [ref]$r)
$bmp = New-Object System.Drawing.Bitmap ($r.R - $r.L), ($r.B - $r.T)
$g = [System.Drawing.Graphics]::FromImage($bmp); $hdc = $g.GetHdc()
[void][W]::PrintWindow($found, $hdc, 2); $g.ReleaseHdc($hdc); $g.Dispose()
$bmp.Save($Out); $bmp.Dispose(); Write-Output "saved $Out"
