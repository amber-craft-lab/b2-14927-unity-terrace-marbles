# Runs EditMode and PlayMode tests and checks the NUnit XML. Exit 0 only when total > 0 and failed == 0.
# Usage: powershell -ExecutionPolicy Bypass -File tools/test.ps1 -Project reference|starter
param(
    [string]$Project = 'reference',
    [string]$ResultName = ''
)
. (Join-Path $PSScriptRoot 'common.ps1')

if (Test-Path (Join-Path $Root "$Project\Assets")) { $projectPath = Join-Path $Root $Project }
elseif (Test-Path (Join-Path $Project 'Assets')) { $projectPath = (Resolve-Path $Project).Path }
else { Write-Host "Unknown project: $Project"; exit 1 }

if (-not $ResultName) { $ResultName = Split-Path -Leaf $projectPath }
$outDir = Join-Path $Root 'out\test'
New-Item -ItemType Directory -Force $outDir | Out-Null

$total = 0; $passed = 0; $failed = 0; $missing = 0
foreach ($platform in 'EditMode', 'PlayMode') {
    $xml = Join-Path $outDir "$ResultName-$platform.xml"
    $log = Join-Path $outDir "$ResultName-$platform.log"
    if (Test-Path $xml) { Remove-Item $xml -Force }
    # -runTests exits by itself; adding -quit would end the editor before the tests run.
    $code = Invoke-Unity -ProjectPath $projectPath -LogFile $log -Arguments @('-runTests', '-testPlatform', $platform, '-testResults', "`"$xml`"")
    if (-not (Test-Path $xml)) {
        $missing++
        Write-Host "[$ResultName] $platform produced no result file (editor exit $code)"
        Select-String -Path $log -Pattern 'error CS\d+' | Select-Object -First 10 | ForEach-Object { Write-Host "  $($_.Line)" }
        continue
    }
    [xml]$doc = Get-Content -Raw -Encoding UTF8 $xml
    $run = $doc.'test-run'
    Write-Host "[$ResultName] $platform total=$($run.total) passed=$($run.passed) failed=$($run.failed) editorExit=$code"
    $total += [int]$run.total
    $passed += [int]$run.passed
    $failed += [int]$run.failed
    foreach ($case in $doc.SelectNodes("//test-case[@result='Failed']")) {
        Write-Host "  FAILED $($case.fullname)"
    }
}

$ok = ($missing -eq 0) -and ($total -gt 0) -and ($failed -eq 0)
Write-Host "[$ResultName] SUMMARY total=$total passed=$passed failed=$failed missingResults=$missing => $(if ($ok) { 'PASS' } else { 'FAIL' })"
if ($ok) { exit 0 }
exit 1
