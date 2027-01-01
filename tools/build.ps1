# Builds the reference project into builds/. Usage: tools/build.ps1 -Targets Windows,WebGL
param([string[]]$Targets = @('Windows', 'WebGL'))
. (Join-Path $PSScriptRoot 'common.ps1')

# "-File" passes "Windows,WebGL" as one string, so split it here.
$list = @($Targets -join ',' -split ',' | ForEach-Object { $_.Trim() } | Where-Object { $_ })
$limit = 45MB
$outDir = Join-Path $Root 'out\build'
New-Item -ItemType Directory -Force $outDir | Out-Null
$ok = $list.Count -gt 0

foreach ($target in $list) {
    switch ($target) {
        'Windows' { $platform = 'Win64'; $method = 'Marble.EditorTools.BuildTool.Windows'; $expected = 'builds\Windows\TerraceMarbles.exe' }
        'WebGL' { $platform = 'WebGL'; $method = 'Marble.EditorTools.BuildTool.WebGL'; $expected = 'builds\WebGL\index.html' }
        default { Write-Host "Unknown target: $target"; exit 1 }
    }
    $folder = Join-Path $Root "builds\$target"
    if (Test-Path $folder) { Remove-Item -Recurse -Force $folder }
    $log = Join-Path $outDir "$target.log"
    $code = Invoke-Unity -ProjectPath (Join-Path $Root 'reference') -LogFile $log -Arguments @('-quit', '-buildTarget', $platform, '-executeMethod', $method)
    if ($code -ne 0 -or -not (Test-Path (Join-Path $Root $expected))) {
        Write-Host "$target build FAILED (editor exit $code)"
        Select-String -Path $log -Pattern 'error CS\d+|Error building' | Select-Object -First 10 | ForEach-Object { Write-Host "  $($_.Line)" }
        $ok = $false
        continue
    }
    Get-ChildItem $folder -Directory -Recurse | Where-Object { $_.Name -match 'DoNotShip|ButDontShipIt' } | Remove-Item -Recurse -Force
    $files = @(Get-ChildItem $folder -Recurse -File)
    $largest = $files | Sort-Object Length -Descending | Select-Object -First 1
    $sum = ($files | Measure-Object Length -Sum).Sum
    Write-Host ("{0} build OK: {1} files, {2:N1} MB total, largest {3} {4:N1} MB" -f $target, $files.Count, ($sum / 1MB), $largest.Name, ($largest.Length / 1MB))
    foreach ($file in ($files | Where-Object { $_.Length -ge $limit })) {
        Write-Host ("  TOO LARGE {0} {1:N1} MB" -f (Get-Relative $file.FullName), ($file.Length / 1MB))
        $ok = $false
    }
}

if ($ok) { exit 0 }
exit 1
