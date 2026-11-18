#Requires -Version 7
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'ProcessOwnership.ps1')
$processId = Get-Random -Minimum 1 -Maximum ([int]::MaxValue - 1)
$startedAt = Get-Date
$owned = @{ $processId = $startedAt }
$parent = [pscustomobject]@{ Id = $processId; StartTime = $startedAt }
$child = [pscustomobject]@{ Id = $processId + 1; StartTime = $startedAt.AddTicks(1) }
if (-not (Test-ChildProcessOwnership $parent $child $owned $startedAt)) { throw 'A child of the original owned parent was rejected.' }
$reusedParent = [pscustomobject]@{ Id = $processId; StartTime = $startedAt.AddTicks(1) }
if (Test-ChildProcessOwnership $reusedParent $child $owned $startedAt) { throw 'An unrelated child was adopted after parent PID reuse.' }
if (Test-ChildProcessOwnership $null $child $owned $startedAt) { throw 'A child without a live owned parent was adopted.' }
$unrelated = [pscustomobject]@{ Id = $processId + 1; StartTime = $startedAt }
if (Test-ChildProcessOwnership $unrelated $child $owned $startedAt) { throw 'An unrelated parent was accepted.' }
$oldChild = [pscustomobject]@{ Id = $child.Id; StartTime = $startedAt.AddTicks(-1) }
if (Test-ChildProcessOwnership $parent $oldChild $owned $startedAt) { throw 'A process older than the invocation was adopted.' }
Write-Output 'Five process-ownership checks passed, including parent PID reuse.'
