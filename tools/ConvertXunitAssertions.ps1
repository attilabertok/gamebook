$ErrorActionPreference = 'Stop'

function Find-CallEnd([string] $text, [int] $openIndex) {
    $depth = 0
    $quote = [char]0
    for ($i = $openIndex; $i -lt $text.Length; $i++) {
        $c = $text[$i]
        if ($quote -ne [char]0) {
            if ($c -eq '\' -and $i + 1 -lt $text.Length) { $i++; continue }
            if ($c -eq $quote) { $quote = [char]0 }
            continue
        }
        if ($c -eq '"' -or $c -eq "'") { $quote = $c; continue }
        if ($c -eq '(') { $depth++; continue }
        if ($c -eq ')') { $depth--; if ($depth -eq 0) { return $i } }
    }
    throw "Unclosed invocation at $openIndex"
}

function Split-Arguments([string] $text) {
    $arguments = [System.Collections.Generic.List[string]]::new()
    $start = 0
    $depth = 0
    $quote = [char]0
    for ($i = 0; $i -lt $text.Length; $i++) {
        $c = $text[$i]
        if ($quote -ne [char]0) {
            if ($c -eq '\' -and $i + 1 -lt $text.Length) { $i++; continue }
            if ($c -eq $quote) { $quote = [char]0 }
            continue
        }
        if ($c -eq '"' -or $c -eq "'") { $quote = $c; continue }
        if ($c -eq '(' -or $c -eq '[' -or $c -eq '{') { $depth++; continue }
        if ($c -eq ')' -or $c -eq ']' -or $c -eq '}') { $depth--; continue }
        if ($c -eq ',' -and $depth -eq 0) {
            $arguments.Add($text.Substring($start, $i - $start).Trim())
            $start = $i + 1
        }
    }
    $arguments.Add($text.Substring($start).Trim())
    return $arguments
}

function Convert-File([string] $path) {
    $text = [System.IO.File]::ReadAllText($path)
    while ($true) {
        $match = [regex]::Match($text, 'Assert\.(Equal|Single|Empty|NotEmpty|True|False|IsType(?:<[^>]+>)?|Contains|DoesNotContain|All)\(')
        if (-not $match.Success) { break }
        $start = $match.Index
        $open = $start + $match.Value.Length - 1
        $end = Find-CallEnd $text $open
        $args = @(Split-Arguments $text.Substring($open + 1, $end - $open - 1))
        $name = $match.Groups[1].Value
        if ($name.StartsWith('IsType<')) { $name = 'IsType' }
        $replacement = switch ($name) {
            'Equal' { "$($args[1]).Should().Be($($args[0]))"; break }
            'Empty' { "$($args[0]).Should().BeEmpty()"; break }
            'NotEmpty' { "$($args[0]).Should().NotBeEmpty()"; break }
            'True' { "$($args[0]).Should().BeTrue()"; break }
            'False' { "$($args[0]).Should().BeFalse()"; break }
            'IsType' {
                $type = ($match.Value -replace '^Assert\.IsType<', '' -replace '>\($', '')
                "$($args[0]).Should().BeOfType<$type>()"; break
            }
            'Contains' { "$($args[1]).Should().Contain($($args[0])$(if ($args.Count -gt 2) { ', ' + $args[2] }))"; break }
            'DoesNotContain' { "$($args[1]).Should().NotContain($($args[0])$(if ($args.Count -gt 2) { ', ' + $args[2] }))"; break }
            'All' { "$($args[0]).Should().AllSatisfy($($args[1]))"; break }
            'Single' {
                $next = $end + 1
                while ($next -lt $text.Length -and [char]::IsWhiteSpace($text[$next])) { $next++ }
                if ($next -lt $text.Length -and $text[$next] -eq ';') {
                    "$($args[0]).Should().ContainSingle()"
                } else {
                    "$($args[0]).Should().ContainSingle()$(if ($args.Count -gt 1) { "($($args[1]))" }).Which"
                }
                break
            }
        }
        $text = $text.Substring(0, $start) + $replacement + $text.Substring($end + 1)
    }
    $text = $text.Replace('.Should().Be([', '.Should().Equal([')
    $repairs = @{
        'completedisposal.IsCompleted.Should().BeFalse()' = 'completed.Should().BeFalse()'
        'viewModel.HasStartedisposal.IsCompleted.Should().BeFalse()' = 'viewModel.HasStarted.Should().BeFalse()'
        'provider.IsDisposedisposal.IsCompleted.Should().BeFalse()' = 'provider.IsDisposed.Should().BeFalse()'
        'disposal.IsCompletedisposal.IsCompleted.Should().BeFalse()' = 'disposal.IsCompleted.Should().BeFalse()'
        'viewModel.CanGoForwardisposal.IsCompleted.Should().BeFalse()' = 'viewModel.CanGoForward.Should().BeFalse()'
        'closeQueued.Task.IsCompletedialog.IsVisible.Should().BeTrue()' = 'closeQueued.Task.IsCompleted.Should().BeTrue()'
        'closeExecuted.Task.IsCompletedialogOperation.IsCompleted.Should().BeFalse()' = 'closeExecuted.Task.IsCompleted.Should().BeFalse()'
        'dialogOperation.IsCompletedialogOperation.IsCompleted.Should().BeFalse()' = 'dialogOperation.IsCompleted.Should().BeFalse()'
        'shutdown.IsCompletedialogOperation.IsCompleted.Should().BeFalse()' = 'shutdown.IsCompleted.Should().BeFalse()'
        'store.SavedEntriestore.SavedEntries.Should().BeEmpty()' = 'store.SavedEntries.Should().BeEmpty()'
    }
    foreach ($repair in $repairs.GetEnumerator()) {
        $text = $text.Replace($repair.Key, $repair.Value)
    }
    [System.IO.File]::WriteAllText($path, $text)
}

if ($MyInvocation.InvocationName -ne '.') {
    Get-ChildItem -Path 'src/tests' -Filter '*.cs' -Recurse | ForEach-Object {
        $path = $_.FullName
        try { Convert-File $path }
        catch { throw "Failed to convert ${path}: $($_.Exception.Message)" }
    }
}
