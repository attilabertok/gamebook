#Requires -Version 7.0
$ErrorActionPreference = 'Stop'

function Test-PublicClass($type) {
    $type -is [Microsoft.CodeAnalysis.CSharp.Syntax.ClassDeclarationSyntax] -and
        $type.Modifiers.Text -ccontains 'public'
}

$projects = @(Get-ChildItem -Path (Join-Path $PSScriptRoot '*/*.Tests.Unit.csproj') -File)
if (!$projects.Count) { throw 'No unit test projects found.' }

foreach ($project in $projects) {
    $methodCount = 0
    $groups = [Collections.Generic.HashSet[string]]::new()
    $fixtures = [Collections.Generic.HashSet[string]]::new()
    $sources = Get-ChildItem -LiteralPath $project.DirectoryName -Recurse -File -Filter '*.cs' |
        Where-Object { $_.FullName -notmatch '[/\\](bin|obj)[/\\]' }

    foreach ($source in $sources) {
        $tree = [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText([IO.File]::ReadAllText($source.FullName))
        $methods = $tree.GetRoot().DescendantNodes() |
            Where-Object { $_ -is [Microsoft.CodeAnalysis.CSharp.Syntax.MethodDeclarationSyntax] }

        foreach ($method in $methods) {
            $attributes = $method.AttributeLists.Attributes.Name
            if (!($attributes | Where-Object { $_ -and $_.ToString() -cmatch '(?:^|[.:])(?:Fact|Theory)(?:Attribute)?$' })) { continue }

            $group = $method.Parent
            $fixture = $group.Parent
            $location = "$($source.Name) / $($method.Identifier.ValueText)"
            if (!(Test-PublicClass $group) -or !(Test-PublicClass $fixture) -or
                $fixture.Identifier.ValueText -cnotlike '*Tests' -or
                $fixture.Modifiers.Text -cnotcontains 'partial' -or
                $group.Modifiers.Text -ccontains 'abstract') {
                throw "$location must belong to a concrete public class nested in a public partial fixture."
            }

            $subject = $fixture.Identifier.ValueText
            $member = $group.Identifier.ValueText
            $baseType = $group.BaseList.Types | Select-Object -First 1
            if (!$baseType -or $baseType.Type.ToString() -cne $subject) {
                throw "$location must be declared in a nested class that directly inherits $subject."
            }

            $mainFile = Join-Path $source.DirectoryName "$subject.cs"
            if ($source.Name -cne "$subject.$member.cs" -or !(Test-Path -LiteralPath $mainFile -PathType Leaf)) {
                throw "$location requires $subject.$member.cs and its companion $subject.cs."
            }

            $methodCount++
            [void]$groups.Add($source.FullName)
            [void]$fixtures.Add($mainFile)
        }
    }

    if (!$methodCount) { throw "No unit test methods found in $($project.Name)." }
    Write-Output "$($project.BaseName) verified $methodCount methods in $($groups.Count) groups and $($fixtures.Count) fixtures."
}
