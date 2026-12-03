# Records docs/demo.gif: builds and runs the scripted demo (docs/Demo.cs) while ffmpeg captures
# the desktop. Needs a running Snapper and ffmpeg on PATH. Takes over the mouse for ~25 s:
# hands off, or the demo stops and nothing is written.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$bin = Join-Path $root 'bin'
New-Item -ItemType Directory -Force $bin | Out-Null
& $csc /nologo /target:winexe /platform:x64 /win32manifest:"$root\app.manifest" `
    /r:System.Windows.Forms.dll /r:System.Drawing.dll /out:"$bin\Demo.exe" `
    "$PSScriptRoot\Demo.cs" "$root\src\Native.cs"
if ($LASTEXITCODE -ne 0) { throw "csc failed with exit code $LASTEXITCODE" }
if (-not (Get-Process Snapper -ErrorAction SilentlyContinue)) { throw 'Start bin\Snapper.exe first.' }

# Created here and held open for the whole run, so each signal outlives either side's handle.
$signal = @{}
foreach ($n in 'Ready', 'Recording', 'Done', 'Stopped') {
    $signal[$n] = New-Object System.Threading.EventWaitHandle($false, 'ManualReset', "Local\SnapperDemo.$n")
}
function Wait-Signal($name, $proc) {
    while (-not $signal[$name].WaitOne(100)) {
        if ($proc.HasExited) { return $false }
    }
    return $true
}

$video = Join-Path $env:TEMP 'snapper-demo.mkv'
$capture = New-Object System.Diagnostics.Process
$capture.StartInfo.FileName = 'ffmpeg'
$capture.StartInfo.Arguments = "-y -loglevel error -f gdigrab -framerate 24 -i desktop -c:v libx264rgb -preset ultrafast -crf 0 `"$video`""
$capture.StartInfo.UseShellExecute = $false
$capture.StartInfo.RedirectStandardInput = $true

$demo = Start-Process "$bin\Demo.exe" -PassThru
if (-not (Wait-Signal 'Ready' $demo)) { throw 'Demo exited before it was ready.' }
[void]$capture.Start()
Start-Sleep -Milliseconds 500
[void]$signal['Recording'].Set()
$finished = Wait-Signal 'Done' $demo
$capture.StandardInput.Write('q')   # ffmpeg finalizes the file on 'q'
$capture.WaitForExit()
[void]$signal['Stopped'].Set()
$demo.WaitForExit()
if (-not $finished) {
    Remove-Item $video -ErrorAction SilentlyContinue
    throw "The mouse moved during the demo (exit code $($demo.ExitCode)); nothing was written. Run again hands-off."
}

$gif = Join-Path $PSScriptRoot 'demo.gif'
ffmpeg -y -loglevel error -i $video -vf "fps=12,scale=1280:-1:flags=lanczos,split[a][b];[a]palettegen=stats_mode=diff[p];[b][p]paletteuse=dither=bayer:bayer_scale=4" -loop 0 $gif
if ($LASTEXITCODE -ne 0) { throw "ffmpeg failed with exit code $LASTEXITCODE" }
Remove-Item $video
Get-Item $gif | Select-Object Name, Length
