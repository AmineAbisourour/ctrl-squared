# Builds the program and starts the new version. A call that is on keeps going, and the new version picks it up.
#   .\tools\restart.ps1          quietly, near the clock
#   .\tools\restart.ps1 -Panel   and open the control panel
param([switch]$Panel)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
Get-Process CtrlSquared -ErrorAction SilentlyContinue | Stop-Process -Force # the program and its safety net both lock the file
Start-Sleep 1
& powershell -NoProfile -ExecutionPolicy Bypass -File "$root\build.ps1"
if ($LASTEXITCODE -ne 0) { throw 'The build failed, and Ctrl2 is not running now' }
# Start it through Explorer. Started from inside the Claude app, Windows would keep its settings private to Claude,
# and it would close together with the terminal it came from.
$link = Join-Path ([IO.Path]::GetTempPath()) 'CtrlSquared-start.lnk'
$s = (New-Object -ComObject WScript.Shell).CreateShortcut($link)
$s.TargetPath = "$root\CtrlSquared.exe"
$s.Arguments = if ($Panel) { '' } else { '--background' }
$s.WorkingDirectory = $root
$s.Save()
Start-Process explorer.exe -ArgumentList "`"$link`""
Start-Sleep 4
if (-not (Get-Process CtrlSquared -ErrorAction SilentlyContinue)) { throw 'Ctrl2 did not start' }
"Ctrl2 $((Get-Item "$root\CtrlSquared.exe").VersionInfo.ProductVersion) is running"
