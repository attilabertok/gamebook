# Requires PowerShell 7 and Windows, matching the desktop test platform.
# Monitors descendants of this invocation, never processes selected by name alone.
[CmdletBinding()]
param(
    [string]$Target = 'Gamebook.slnx',
    [string]$Filter,
    [ValidateRange(1, 3600)][int]$TimeoutSeconds = 180,
    [ValidateRange(1, 32768)][int]$PrivateMemoryLimitMB = 512
)

$ErrorActionPreference = 'Stop'
$repositoryPath = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
. (Join-Path $repositoryPath 'tools/ProcessOwnership.ps1')
$resultsPath = Join-Path ([IO.Path]::GetTempPath()) ('gamebook-tests-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $resultsPath | Out-Null
$startInfo = [Diagnostics.ProcessStartInfo]::new('dotnet')
$startInfo.WorkingDirectory = $repositoryPath
$startInfo.UseShellExecute = $false
foreach ($argument in @('test', $Target, '--no-build', '--no-restore', '--verbosity', 'quiet', '--logger', 'trx', '--results-directory', $resultsPath)) {
    $startInfo.ArgumentList.Add($argument)
}
if (-not [string]::IsNullOrWhiteSpace($Filter)) {
    $startInfo.ArgumentList.Add('--filter')
    $startInfo.ArgumentList.Add($Filter)
}

$runner = [Diagnostics.Process]::Start($startInfo)
$owned = @{ $runner.Id = $runner.StartTime }
$clock = [Diagnostics.Stopwatch]::StartNew()
$stopReason = $null
try {
    while (-not $runner.HasExited) {
        $processes = @(Get-CimInstance Win32_Process | Select-Object ProcessId, ParentProcessId)
        do {
            $discovered = $false
            foreach ($candidate in $processes) {
                $candidateId = [int]$candidate.ProcessId
                if ($owned.ContainsKey([int]$candidate.ParentProcessId) -and -not $owned.ContainsKey($candidateId)) {
                    $parent = Get-Process -Id ([int]$candidate.ParentProcessId) -ErrorAction SilentlyContinue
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
            if ($null -ne $candidate -and $candidate.StartTime -eq $owned[$ownedId] -and $candidate.PrivateMemorySize64 -gt $PrivateMemoryLimitMB * 1MB) {
                $stopReason = "PID $ownedId exceeded the $PrivateMemoryLimitMB MB private-memory limit."
            }
        }
        if ($clock.Elapsed.TotalSeconds -gt $TimeoutSeconds) {
            $stopReason = "Exceeded the $TimeoutSeconds second timeout."
        }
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

Write-Output "Test results: $resultsPath"
if ($null -ne $stopReason) { Write-Error $stopReason; exit 2 }
$runner.WaitForExit()
if ($runner.ExitCode -ne 0) { exit $runner.ExitCode }
$executed = 0
foreach ($resultFile in Get-ChildItem -LiteralPath $resultsPath -Filter '*.trx') {
    [xml]$report = Get-Content -LiteralPath $resultFile.FullName -Raw
    $executed += [int]$report.TestRun.ResultSummary.Counters.executed
}
if ($executed -eq 0) { Write-Error 'No tests executed; check the target and filter.'; exit 3 }
Write-Output "Executed $executed tests within the configured limits."
