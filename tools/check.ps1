# Looks at the live state, or draws the panel and the call bar. Presses nothing, so it is safe during a call.
#   .\tools\check.ps1                     what the helper can see right now, and the end of its log
#   .\tools\check.ps1 -Pictures <folder>  pictures of the panel (light and dark) and the bar, drawn off screen
param([string]$Pictures)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$out = Join-Path ([IO.Path]::GetTempPath()) 'CtrlSquaredCheck'
New-Item -ItemType Directory -Force $out | Out-Null
if (-not (Test-Path "$root\app.ico")) { throw 'Build first: .\build.ps1' }
$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$sources = Get-ChildItem "$root\src\*.cs" | ForEach-Object FullName
& "$fw\csc.exe" /nologo /nowarn:169,414,649 /target:exe /main:Check "/out:$out\Check.exe" "/resource:$root\app.ico,app.ico" "/lib:$fw\WPF" /r:UIAutomationClient.dll /r:UIAutomationTypes.dll /r:WindowsBase.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll $sources "$PSScriptRoot\Check.cs"
if ($LASTEXITCODE -ne 0) { throw 'The check did not build' }
if ($Pictures) {
    New-Item -ItemType Directory -Force $Pictures | Out-Null
    & "$out\Check.exe" pictures (Resolve-Path $Pictures).Path
    return
}
$running = @(Get-CimInstance Win32_Process -Filter "Name='CtrlSquared.exe'")
"running:            $(($running | ForEach-Object { if ($_.CommandLine -match '--safety-net') { 'safety net' } else { "Ctrl2 from $($_.ExecutablePath)" } }) -join ', ')"
& "$out\Check.exe"
'--- log'
Get-Content "$env:LOCALAPPDATA\Programs\CtrlSquared\log.txt" -ErrorAction SilentlyContinue | Select-Object -Last 12
