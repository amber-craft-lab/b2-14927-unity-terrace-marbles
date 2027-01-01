# Shared helpers for the PowerShell tools. Dot-sourced; ASCII only.
$ErrorActionPreference = 'Stop'
$script:Root = Split-Path -Parent $PSScriptRoot
$script:UnityVersion = '6000.7.1f1'

function Get-UnityExe {
    $candidates = @(
        $env:UNITY_EXE,
        "D:\Unity\Editors\$UnityVersion\Editor\Unity.exe",
        "$env:ProgramFiles\Unity\Hub\Editor\$UnityVersion\Editor\Unity.exe"
    )
    foreach ($path in $candidates) {
        if ($path -and (Test-Path $path)) { return $path }
    }
    Write-Host "Unity $UnityVersion not found. Set UNITY_EXE to the editor path."
    exit 1
}

# Runs a headless Unity editor and waits for it. -batchmode -nographics are always added.
function Invoke-Unity {
    param([string]$ProjectPath, [string[]]$Arguments, [string]$LogFile)
    $all = @('-batchmode', '-nographics', '-projectPath', "`"$ProjectPath`"", '-logFile', "`"$LogFile`"") + $Arguments
    $process = Start-Process -FilePath (Get-UnityExe) -ArgumentList $all -PassThru -WindowStyle Hidden
    $null = $process.Handle
    $process.WaitForExit()
    return $process.ExitCode
}

# Prints a path relative to the repository so logs carry no machine specific folders.
function Get-Relative([string]$Path) {
    if ($Path.StartsWith($Root, [StringComparison]::OrdinalIgnoreCase)) { return $Path.Substring($Root.Length).TrimStart('\') }
    return (Split-Path -Leaf $Path)
}
