# Copies the freshly built app into build\wintest for manual/live tests, keeping that folder's
# guiConfigs (subscriptions, settings). dist\ stays a clean release package.
$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot -Parent
$src = Get-ChildItem "$root\dist" -Directory -Filter "gozar-*-win-x64" | Select-Object -First 1
$dst = "$root\build\wintest"
New-Item -ItemType Directory -Force $dst | Out-Null
robocopy $src.FullName $dst /E /XD guiConfigs guiLogs guiTemps binConfigs /NFL /NDL /NJH /NJS /NP | Out-Null
if ($LASTEXITCODE -ge 8) { throw "copy failed ($LASTEXITCODE)" }
"synced to $dst"
