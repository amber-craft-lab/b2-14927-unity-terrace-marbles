# Swaps the reference pressure plate for the OverlapBox implementation in the given project copy.
# Usage: powershell -ExecutionPolicy Bypass -File alt_solution/apply.ps1 -Target <project folder>
param([Parameter(Mandatory = $true)][string]$Target)
$ErrorActionPreference = 'Stop'

$destination = Join-Path $Target 'Assets\Scripts\Runtime\PressurePlate.cs'
if (-not (Test-Path $destination)) { Write-Host "PressurePlate.cs not found under $Target"; exit 1 }
Copy-Item (Join-Path $PSScriptRoot 'PressurePlate.cs') $destination -Force
Write-Host 'alt_solution applied: PressurePlate now uses Physics2D.OverlapBox'
exit 0
