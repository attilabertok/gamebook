$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/ConvertXunitAssertions.ps1"

function Restore-File([string] $path) {
    $relative = $path.Substring((Get-Location).Path.Length + 1).Replace('\', '/')
    $original = (& git show ":$relative") -join "`n"
    $text = [System.IO.File]::ReadAllText($path)
    $offset = 0
    while ($true) {
        $match = ([regex]::new('Assert\.(Equal|Single|Empty|NotEmpty|True|False|IsType(?:<[^>]+>)?|Contains|DoesNotContain|All)\(')).Match($original, $offset)
        if (-not $match.Success) { break }
        $open = $match.Index + $match.Value.Length - 1
        $end = Find-CallEnd $original $open
        $args = @(Split-Arguments $original.Substring($open + 1, $end - $open - 1))
        $name = $match.Groups[1].Value
        $first = if ($args.Count -eq 1) { $args[0][0] } else { $args[0] }
        $replacement = switch -Regex ($name) {
            '^Equal$' { "$($args[1]).Should().Be($($args[0]))"; break }
            '^Empty$' { "$first.Should().BeEmpty()"; break }
            '^NotEmpty$' { "$first.Should().NotBeEmpty()"; break }
            '^True$' { "$first.Should().BeTrue()"; break }
            '^False$' { "$first.Should().BeFalse()"; break }
            '^IsType' {
                $type = ($match.Value -replace '^Assert\.IsType<', '' -replace '>\($', '')
                "$first.Should().BeOfType<$type>()"; break
            }
            '^Contains$' { "$($args[1]).Should().Contain($($args[0])$(if ($args.Count -gt 2) { ', ' + $args[2] }))"; break }
            '^DoesNotContain$' { "$($args[1]).Should().NotContain($($args[0])$(if ($args.Count -gt 2) { ', ' + $args[2] }))"; break }
            '^All$' { "$($args[0]).Should().AllSatisfy($($args[1]))"; break }
            '^Single$' {
                $next = $end + 1
                while ($next -lt $original.Length -and [char]::IsWhiteSpace($original[$next])) { $next++ }
                if ($next -lt $original.Length -and $original[$next] -eq ';') { "$first.Should().ContainSingle()" }
                else { "$first.Should().ContainSingle()$(if ($args.Count -gt 1) { "($($args[1]))" }).Which" }
                break
            }
        }
        $old = $original.Substring($match.Index, $end - $match.Index + 1)
        $text = $text.Replace($replacement, $old)
        $offset = $end + 1
    }
    [System.IO.File]::WriteAllText($path, $text)
}

Get-ChildItem -Path 'src/tests' -Filter '*.cs' -Recurse | ForEach-Object { Restore-File $_.FullName }
