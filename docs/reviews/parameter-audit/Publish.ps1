# Run from the repository root in PowerShell 7. DecisionFiles are only needed for new findings.
param([string[]]$DecisionFiles = @(), [string]$OutputDirectory = 'docs/reviews')
$ErrorActionPreference = 'Stop'
$prefix = '2026-11-26-parameter-review'
$source = Get-Content -Raw .superpowers/gbt-001/data.json | ConvertFrom-Json -AsHashtable
$manifest = Get-Content "docs/reviews/$prefix-source-manifest.txt"
$baseline = "docs/reviews/$prefix-inventory.tsv"
$decisions = @{}
$identifiers = @{}
$nextId = 1
if (Test-Path -LiteralPath $baseline) {
    foreach ($finding in (Import-Csv $baseline -Delimiter "`t")) {
        $identifiers.Add($finding.Location, $finding.ID)
        $nextId = [Math]::Max($nextId, 1 + [int]$finding.ID.Substring(4))
        if ($finding.StructuralCategory) {
            $decisions[$finding.Location] = @($finding.StructuralCategory, $finding.StructuralPriority, $finding.StructuralAction, $finding.Signature)
        }
    }
}
foreach ($file in $DecisionFiles) {
    foreach ($line in (Get-Content -LiteralPath $file)) {
        $location, $category, $priority, $action = $line -split "`t", 4
        $decisions[$location] = @($category, $priority, $action)
    }
}

$declarations = @{}
$implementations = @{}
$pairs = @{}
$primitive = '^(bool|string|int|long|double|byte|ActId|ChapterId|SceneId|EntryCode|EntryId)\??$'
function Test-GroupType($type) {
    $type -match $primitive -or $type -match '^(CharacterName|NameColor|CharacterUsageCounts)$'
}
function Get-Pairs($parameters) {
    for ($i = 1; $i -lt $parameters.Count; $i++) {
        $first, $second = $parameters[($i-1)..$i]
        if ((Test-GroupType $first.Type) -and (Test-GroupType $second.Type)) {
            $first.Name.ToLowerInvariant() + ' ' + $second.Name.ToLowerInvariant()
        }
    }
}
foreach ($row in $source.Rows) {
    $place = $row.File + ':' + $row.Line
    $declarations[$row.Key] += @($place)
    foreach ($key in $row.Contracts) { $implementations[$key] += @($place) }
    foreach ($pair in (Get-Pairs $row.Parameters | Select-Object -Unique)) { $pairs[$pair]++ }
}

function Get-TokenDecision($row, $token) {
    $family = (@($row.Key) + @($row.Contracts)) -join ' '
    if ($row.Contracts -match '^(Microsoft|Avalonia|System)\.') {
        return 'justified-exception','P2','Match the framework contract and its cancellation semantics.'
    }
    if ($row.Type -match 'UiOperation(Guard|Runner)$') {
        return 'contract-change','P1','Review the defining partial and its implementation together. Preserve CallerMemberName attribution and positional callers across the runner and both guards.'
    }
    if ($row.Parameters[-1].Type -ne 'CancellationToken') {
        $priority = if ($family -match 'PickExistingDatabaseAsync|DatabaseSelectionWorkflow|GamebookDatabaseUpgradeService') { 'P0' } else { 'P1' }
        return 'contract-change',$priority,'Move the trailing path or suggestion ahead of the optional token. Update positional callers, overloads and any matching contract together.'
    }
    if ($family -match 'M:Gamebook\.Application\.(Authoring\.IGamebookStore|IEntrySource|ICharacterSource|IGamebookStartEntryStore)\.') {
        return 'contract-change','P0','Change the port, concrete type and corresponding fakes together. Default cancellation at the call boundary and continue passing received tokens to storage.'
    }
    if ($row.Kind -eq 'local') {
        return 'justified-exception','P2','This local callback receives the token from its delegate invocation. Keep forwarding the supplied operation token.'
    }
    if ($token.Default -eq 'default' -and $token.Name -eq 'cancellationToken') {
        return 'not-a-finding','P2','Already uses the trailing optional token convention.'
    }
    $change = if ($token.Default -eq 'default') { 'The default already exists. Rename ct only with a review of named arguments.' }
        else { 'Declare CancellationToken cancellationToken = default and continue forwarding the supplied token.' }
    if ($row.Contracts.Count -or $row.Kind -eq 'interface' -or $row.PublicSurface) {
        return 'contract-change','P1',($change + ' Check concrete and interface calls, named arguments, and overload resolution.')
    }
    return 'mechanical','P2',$change
}

function Format-Sites($sites) {
    $locations = @{}
    foreach ($site in $sites) {
        if ($site -match '^(.*):(\d+)$') { $locations[$Matches[1]] += @([int]$Matches[2]) }
    }
    $groups = foreach ($file in ($locations.Keys | Sort-Object -CaseSensitive)) {
        $file + ':' + (($locations[$file] | Sort-Object -Unique) -join ',')
    }
    $groups -join ' '
}

function Get-Checkpoint($row, $testSites) {
    $tests = @(foreach ($site in $testSites) {
        if ($site -match '/([A-Za-z0-9_]+Tests)(?:\.[^/]*)?\.cs:\d+$') { $Matches[1] }
    })
    if ($row.File -match '/([A-Za-z0-9_]+Tests)(?:\.[^/]*)?\.cs$') { $tests += $Matches[1] }
    if ($tests.Count) {
        return (($tests | Sort-Object -Unique | ForEach-Object { 'FullyQualifiedName~' + $_ }) -join '|')
    }
    switch -Regex ($row.Type) {
        'DatabaseFilePicker|DatabaseSelectionWorkflow' { return 'FullyQualifiedName~DatabaseFilePickerTests|FullyQualifiedName~DatabaseSelectionWorkflowTests' }
        'UiOperation(Guard|Runner)' { return 'FullyQualifiedName~UiOperationRunnerTests|FullyQualifiedName~OperationLoggingTests' }
        'GamebookStore|EditorAuthoringService' { return 'FullyQualifiedName~EditorAuthoringServiceTests|FullyQualifiedName~EfGamebookStoreTests' }
        'Source|StartEntryStore' { return 'FullyQualifiedName~ReaderControllerTests|FullyQualifiedName~EfEntrySourceTests|FullyQualifiedName~StartEntryStoreTests' }
        'Upgrade|DatabaseValidator|RecentBook' { return 'FullyQualifiedName~GamebookDatabaseUpgradeServiceTests|FullyQualifiedName~GamebookDatabaseValidatorTests|FullyQualifiedName~RecentBookHistoryTests' }
        'Gamebook\.Editor' { return 'FullyQualifiedName~Gamebook.Desktop.Tests.Editor' }
        'Gamebook\.(UI|Desktop)' { return 'FullyQualifiedName~Gamebook.Desktop.Tests' }
        'Gamebook\.(Application|Infrastructure|Domain)' { return 'FullyQualifiedName~Gamebook.' + $Matches[1] + '.Tests' }
        default { return 'Full solution' }
    }
}

$findings = [Collections.Generic.List[object]]::new()
$byFile = @{}
$seen = @{}
foreach ($row in $source.Rows) {
    $place = $row.File + ':' + $row.Line
    $p = $row.Parameters
    $repeated = @(Get-Pairs $p | Where-Object { $pairs[$_] -gt 1 } | Select-Object -Unique)
    $triggers = @(
        if ($p.Count -ge 4) { 'length' }
        if ($p.Type -match '^(bool|System\.Boolean)\??$') { 'boolean' }
        if ($row.Kind -match 'constructor' -and $p.Type -match '(^|\.)ILogger([<?]|$)') { 'logger' }
        if ($repeated) { 'repeated group' }
        if ($p.Count -ge 3 -and @($p | Where-Object { $_.Type -match $primitive }).Count -eq $p.Count) { 'primitive group' }
    )
    $token = $p | Where-Object Type -eq 'CancellationToken'
    $decision = $decisions[$place]
    if (!$triggers -and !$token -and !$decision) { continue }
    if ($triggers -and !$decision) { throw "Missing structural review at $place ($triggers)" }
    if ($decision) {
        if ($decision.Count -gt 3 -and $decision[3] -cne $row.Signature) { throw "Re-review changed signature at $place" }
        if ($decision[0] -notin @('mechanical','abstraction-needed','contract-change','justified-exception','not-a-finding') -or $decision[1] -notmatch '^P[012]$' -or !$decision[2]) { throw "Invalid decision at $place" }
        $seen[$place] = $true
        if (!$triggers) { $triggers += 'call-site review' }
    }
    $tokenDecision = if ($token) { Get-TokenDecision $row $token }
    if ($token) { $triggers += 'cancellation' }
    $sites = $source.References[$row.Key]
    $contracts = foreach ($key in $row.Contracts) {
        if ($declarations.ContainsKey($key)) { $declarations[$key] } else { $key }
    }
    $categories = @($decision | Select-Object -First 1) + @($tokenDecision | Select-Object -First 1)
    $planned = @($categories | Where-Object { $_ -in @('contract-change','mechanical','abstraction-needed') }).Count -gt 0
    $profile = if (!$planned) { 'retain' }
        elseif ($row.Type -match 'SessionRootSwitchCoordinator|GamebookDatabaseUpgradeService|EditorNavigationService' -and $decision -and $decision[1] -eq 'P0') { 'lifecycle' }
        elseif ($categories -contains 'contract-change' -and ($row.Kind -eq 'interface' -or $row.Contracts.Count)) { 'coordinated contract' }
        elseif ($categories -contains 'abstraction-needed') { 'abstraction' }
        elseif ($categories -contains 'contract-change') { 'call surface' }
        else { 'local edit' }
    if (!$identifiers.ContainsKey($place)) {
        $identifiers.Add($place, 'PAR-{0:D3}' -f $nextId)
        $nextId++
    }
    $record = [pscustomobject][ordered]@{
        ID = $identifiers[$place]
        Location = $place
        EndLine = $row.End
        Type = $row.Type
        Kind = $row.Kind
        Signature = $row.Signature
        Count = $p.Count
        Triggers = $triggers -join ', '
        RepeatedPairs = $repeated -join ' / '
        StructuralCategory = $decision ? $decision[0] : ''
        StructuralPriority = $decision ? $decision[1] : ''
        StructuralAction = $decision ? $decision[2] : ''
        TokenCategory = $token ? $tokenDecision[0] : ''
        TokenPriority = $token ? $tokenDecision[1] : ''
        TokenAction = $token ? $tokenDecision[2] : ''
        Status = $planned ? 'planned' : 'reviewed'
        EffortRiskProfile = $profile
        PublicSurface = $row.PublicSurface
        Contract = $contracts -join ' '
        Implementations = $implementations[$row.Key] -join ' '
        PartialParts = if ($declarations[$row.Key].Count -gt 1) { $declarations[$row.Key] -join ' ' } else { '' }
        SourceReferences = Format-Sites ($sites | Where-Object { $_ -and $_ -notlike 'src/tests/*' })
        TestReferences = Format-Sites ($sites | Where-Object { $_ -like 'src/tests/*' })
        TestFilter = Get-Checkpoint $row ($sites | Where-Object { $_ -like 'src/tests/*' })
    }
    $findings.Add($record)
    $byFile[$row.File] += @($record.ID)
}
foreach ($place in $decisions.Keys) { if (!$seen[$place]) { throw "Stale review location: $place" } }
$findings | Export-Csv "$OutputDirectory/$prefix-inventory.tsv" -Delimiter "`t" -UseQuotes AsNeeded
$fileGroups = $source.Rows | Group-Object -Property { $_.File } -AsHashTable -AsString
$coverage = foreach ($file in $manifest) {
    $items = @($fileGroups[$file] | Where-Object { $_ })
    $line = [ordered]@{ File=$file; Status=$byFile[$file] ? 'candidate' : 'reviewed' }
    foreach ($kind in @('method','constructor','primary constructor','interface','delegate','local')) {
        $line[$kind] = @($items | Where-Object { $_.Kind -eq $kind }).Count
    }
    $line['Findings'] = $byFile[$file] -join ' '
    [pscustomobject]$line
}
$coverage | Export-Csv "$OutputDirectory/$prefix-coverage.tsv" -Delimiter "`t"
"$($findings.Count) declarations in $($byFile.Count) candidate files, $($coverage.Count) files reconciled."
