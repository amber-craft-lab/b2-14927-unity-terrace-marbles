# Applies each mutant to an isolated copy of reference/ and requires the tests to fail,
# then applies alt_solution/ and requires them to pass. The copies are removed afterwards.
. (Join-Path $PSScriptRoot 'common.ps1')

$work = Join-Path $Root 'out\_work'
$testScript = Join-Path $PSScriptRoot 'test.ps1'

# Editor child processes can hold a copy for a moment after exit, so deletion is retried.
function Remove-Tree([string]$Path) {
    for ($i = 0; $i -lt 20 -and (Test-Path $Path); $i++) {
        Remove-Item -Recurse -Force $Path -ErrorAction SilentlyContinue
        if (Test-Path $Path) { Start-Sleep -Seconds 1 }
    }
    if (Test-Path $Path) { Write-Host "warning: could not remove $(Get-Relative $Path)" }
}

function New-Copy([string]$Name) {
    $copy = Join-Path $work $Name
    New-Item -ItemType Directory -Force $copy | Out-Null
    foreach ($folder in 'Assets', 'Packages', 'ProjectSettings', 'Library') {
        $source = Join-Path $Root "reference\$folder"
        if (Test-Path $source) { Copy-Item -Recurse -Force $source (Join-Path $copy $folder) }
    }
    return $copy
}

function Invoke-Tests([string]$Copy, [string]$Name) {
    $output = & powershell -NoProfile -ExecutionPolicy Bypass -File $testScript -Project $Copy -ResultName $Name
    return @{ Code = $LASTEXITCODE; Lines = $output }
}

Remove-Tree $work
New-Item -ItemType Directory -Force $work | Out-Null
$caught = 0
$patches = @(Get-ChildItem (Join-Path $Root 'mutants\*.patch') | Sort-Object Name)
$altGreen = $false

try {
    # Stops git from treating the copies as part of an enclosing repository.
    $env:GIT_CEILING_DIRECTORIES = $work
    foreach ($patch in $patches) {
        $name = $patch.BaseName
        $copy = New-Copy $name
        Push-Location $copy
        try { git apply --whitespace=nowarn $patch.FullName; $applied = $LASTEXITCODE } finally { Pop-Location }
        $changed = $false
        foreach ($line in (Select-String -Path $patch.FullName -Pattern '^\+\+\+ b/(.+)$')) {
            $relative = $line.Matches[0].Groups[1].Value.Trim()
            $original = Get-FileHash (Join-Path $Root "reference\$relative")
            if ((Get-FileHash (Join-Path $copy $relative)).Hash -ne $original.Hash) { $changed = $true }
        }
        if ($applied -ne 0 -or -not $changed) {
            Write-Host "$name : patch did not apply"
            continue
        }
        $result = Invoke-Tests $copy $name
        $result.Lines | Where-Object { $_ -match 'FAILED|SUMMARY' } | ForEach-Object { Write-Host "  $_" }
        # A mutant counts as caught only when tests ran and assertions failed, not when compilation broke.
        $ran = ($result.Lines -join "`n") -match 'SUMMARY total=[1-9]\d* passed=\d+ failed=[1-9]\d* missingResults=0'
        if ($result.Code -eq 1 -and $ran) { $caught++; Write-Host "$name : CAUGHT" }
        else { Write-Host "$name : NOT CAUGHT" }
        Remove-Tree $copy
    }

    $copy = New-Copy 'alt_solution'
    & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $Root 'alt_solution\apply.ps1') -Target $copy | ForEach-Object { Write-Host "  $_" }
    if ($LASTEXITCODE -eq 0) {
        $result = Invoke-Tests $copy 'alt_solution'
        $result.Lines | Where-Object { $_ -match 'total=|FAILED|SUMMARY' } | ForEach-Object { Write-Host "  $_" }
        $altGreen = ($result.Code -eq 0)
    }
}
finally {
    Remove-Item Env:\GIT_CEILING_DIRECTORIES -ErrorAction SilentlyContinue
    Remove-Tree $work
}

Write-Host "MUTANTS caught $caught/$($patches.Count); alt_solution $(if ($altGreen) { 'PASS' } else { 'FAIL' })"
if ($patches.Count -eq 5 -and $caught -eq 5 -and $altGreen) { exit 0 }
exit 1
