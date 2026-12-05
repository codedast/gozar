# Minimal UI Automation driver for testing the gozar Windows app.
#   uia.ps1 -Action dump                       list visible element names
#   uia.ps1 -Action click -Name "افزودن"       invoke the first button with that name
#   uia.ps1 -Action type  -Value "text"        set the first edit box's value
param([string]$Action = "dump", [string]$Name = "", [string]$Value = "", [string]$Process = "gozar")
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$A = [System.Windows.Automation.AutomationElement]
$pids = (Get-Process -Name $Process -ErrorAction Stop).Id
$wins = $A::RootElement.FindAll([System.Windows.Automation.TreeScope]::Children, [System.Windows.Automation.Condition]::TrueCondition) |
    Where-Object { $pids -contains $_.Current.ProcessId -and $_.Current.Name -like "*gozar*" }
if (-not $wins) { Write-Error "gozar window not found"; exit 1 }
$win = $wins | Select-Object -First 1
$all = $win.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
switch ($Action) {
  "dump" {
    $all | Where-Object { $_.Current.Name -and -not $_.Current.IsOffscreen } |
      ForEach-Object { "{0}`t{1}" -f $_.Current.ControlType.ProgrammaticName.Replace("ControlType.", ""), $_.Current.Name } |
      Select-Object -Unique
  }
  "click" {
    $el = $all | Where-Object { $_.Current.Name -eq $Name -and $_.Current.IsEnabled } | Select-Object -First 1
    if (-not $el) { Write-Error "not found: $Name"; exit 1 }
    $p = $null
    if ($el.TryGetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern, [ref]$p)) { $p.Invoke() }
    elseif ($el.TryGetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern, [ref]$p)) { $p.Select() }
    elseif ($el.TryGetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern, [ref]$p)) { $p.Toggle() }
    else { Write-Error "no invoke pattern: $Name"; exit 1 }
    "clicked $Name"
  }
  "type" {
    $el = $all | Where-Object { $_.Current.ControlType -eq [System.Windows.Automation.ControlType]::Edit } | Select-Object -First 1
    if (-not $el) { Write-Error "no edit box"; exit 1 }
    $el.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue($Value)
    "typed"
  }
}
