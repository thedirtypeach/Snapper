# Builds and runs SelfTest. With -EndToEnd, also drags a real window against a running Snapper
# (start bin\Snapper.exe first); that part moves the mouse on the primary monitor for ~20 s.
param([switch]$EndToEnd)
$ErrorActionPreference = 'Stop'
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$out = Join-Path $PSScriptRoot 'bin'
New-Item -ItemType Directory -Force $out | Out-Null
& $csc /nologo /target:exe /platform:x64 /win32manifest:"$PSScriptRoot\app.manifest" `
    /r:System.Windows.Forms.dll /r:System.Drawing.dll /out:"$out\SelfTest.exe" `
    "$PSScriptRoot\test\SelfTest.cs" "$PSScriptRoot\src\Zones.cs" "$PSScriptRoot\src\Native.cs"
if ($LASTEXITCODE -ne 0) { throw "csc failed with exit code $LASTEXITCODE" }
if ($EndToEnd) { & "$out\SelfTest.exe" --e2e } else { & "$out\SelfTest.exe" }
exit $LASTEXITCODE
