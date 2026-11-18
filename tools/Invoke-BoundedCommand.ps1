#Requires -Version 7
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$FilePath,
    [string[]]$Arguments = @(),
    [ValidateRange(1, 3600)][int]$TimeoutSeconds = 180,
    [ValidateRange(1, 32768)][int]$PrivateMemoryLimitMB = 512
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'ProcessOwnership.ps1')
$startInfo = [Diagnostics.ProcessStartInfo]::new($FilePath)
$startInfo.UseShellExecute = $false
$startInfo.CreateNoWindow = $true
$startInfo.WindowStyle = [Diagnostics.ProcessWindowStyle]::Hidden
foreach ($argument in $Arguments) { $startInfo.ArgumentList.Add($argument) }
$runner = [Diagnostics.Process]::Start($startInfo)
$owned = @{ $runner.Id = $runner.StartTime }
$clock = [Diagnostics.Stopwatch]::StartNew()
$stopReason = $null
$peakMemoryMB = 0
try {
    while (-not $runner.HasExited) {
        $processes = @(Get-CimInstance Win32_Process | Select-Object ProcessId, ParentProcessId)
        do {
            $discovered = $false
            foreach ($candidate in $processes) {
                $candidateId = [int]$candidate.ProcessId
                $parentId = [int]$candidate.ParentProcessId
                if ($owned.ContainsKey($parentId) -and -not $owned.ContainsKey($candidateId)) {
                    $parent = Get-Process -Id $parentId -ErrorAction SilentlyContinue
                    $child = Get-Process -Id $candidateId -ErrorAction SilentlyContinue
                    if (Test-ChildProcessOwnership $parent $child $owned $runner.StartTime) {
                        $owned[$candidateId] = $child.StartTime
                        $discovered = $true
                    }
                }
            }
        } while ($discovered)

        foreach ($ownedId in @($owned.Keys)) {
            $candidate = Get-Process -Id $ownedId -ErrorAction SilentlyContinue
            if ($null -ne $candidate -and $candidate.StartTime -eq $owned[$ownedId]) {
                $memoryMB = $candidate.PrivateMemorySize64 / 1MB
                $peakMemoryMB = [Math]::Max($peakMemoryMB, $memoryMB)
                if ($memoryMB -gt $PrivateMemoryLimitMB) { $stopReason = "PID $ownedId exceeded $PrivateMemoryLimitMB MB private memory." }
            }
        }
        if ($clock.Elapsed.TotalSeconds -gt $TimeoutSeconds) { $stopReason = "Exceeded $TimeoutSeconds seconds." }
        if ($null -ne $stopReason) { break }
        Start-Sleep -Milliseconds 100
        $runner.Refresh()
    }
}
finally {
    foreach ($ownedId in @($owned.Keys)) {
        $remaining = Get-Process -Id $ownedId -ErrorAction SilentlyContinue
        if ($null -ne $remaining -and $remaining.StartTime -eq $owned[$ownedId]) {
            $remaining.Kill($true)
            $remaining.WaitForExit()
        }
    }
}

Write-Host "Peak private memory per owned process: $([Math]::Round($peakMemoryMB)) MB."
if ($null -ne $stopReason) { Write-Error $stopReason -ErrorAction Continue; exit 2 }
$runner.WaitForExit()
exit $runner.ExitCode
