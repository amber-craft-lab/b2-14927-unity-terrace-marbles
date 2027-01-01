# Plays the Windows build through the sample scripts, scores them and checks the WebGL build.
# Usage: tools/play.ps1 -All   or   tools/play.ps1 -Level L03
param(
    [switch]$All,
    [string]$Level = ''
)
. (Join-Path $PSScriptRoot 'common.ps1')

$exe = Join-Path $Root 'builds\Windows\TerraceMarbles.exe'
if (-not (Test-Path $exe)) { Write-Host 'Windows build missing. Run tools/build.ps1 first.'; exit 1 }
if ($All) { $levels = 'L01', 'L02', 'L03', 'L04', 'L05', 'L06' }
elseif ($Level) { $levels = @($Level) }
else { Write-Host 'Pass -All or -Level L0x'; exit 1 }

$outDir = Join-Path $Root 'out\play'
New-Item -ItemType Directory -Force $outDir | Out-Null
$ok = $true
$sum = 0.0

foreach ($id in $levels) {
    $script = Join-Path $Root "agent\sample_moves\$id.jsonl"
    $report = Join-Path $Root "agent\sample_moves\$id.report.json"
    if (-not (Test-Path $script)) { Write-Host "$id : script missing"; $ok = $false; continue }
    if (Test-Path $report) { Remove-Item $report -Force }
    $arguments = @('-batchmode', '-nographics', '-agentScript', "`"$script`"", '-report', "`"$report`"", '-logFile', "`"$(Join-Path $outDir "$id.log")`"")
    $process = Start-Process -FilePath $exe -ArgumentList $arguments -PassThru -WindowStyle Hidden
    $null = $process.Handle
    if (-not $process.WaitForExit(120000)) {
        Stop-Process -Id $process.Id -Force
        Write-Host "$id : timed out"
        $ok = $false
        continue
    }
    if (-not (Test-Path $report)) { Write-Host "$id : no report (exit $($process.ExitCode))"; $ok = $false; continue }
    $data = Get-Content -Raw -Encoding UTF8 $report | ConvertFrom-Json
    $runs = ($data.runs | ForEach-Object { "$($_.result)($($_.steps))" }) -join ' '
    $part = $data.scores[0]
    Write-Host "$id : exit=$($process.ExitCode) score=$($data.score) [pass=$($part.pass) economy=$($part.economy) noIllegal=$($part.noIllegal) adapt=$($part.adaptation)] runs=$runs"
    $sum += [double]$data.score
    if ($process.ExitCode -ne 0) { $ok = $false }
}

Write-Host ("RUBRIC mean score {0:N1}/100 over {1} level(s)" -f ($sum / $levels.Count), $levels.Count)

# WebGL check in headless Chromium. Playwright is installed into tools/ on first use.
if (-not (Test-Path (Join-Path $PSScriptRoot 'node_modules\playwright'))) {
    Push-Location $PSScriptRoot
    try { & npm.cmd install --no-audit --no-fund --loglevel=error | Out-Null } finally { Pop-Location }
}
$ErrorActionPreference = 'Continue'
& node (Join-Path $PSScriptRoot 'verify_webgl.mjs')
if ($LASTEXITCODE -ne 0) { $ok = $false }

Write-Host "PLAY $(if ($ok) { 'PASS' } else { 'FAIL' })"
if ($ok) { exit 0 }
exit 1
