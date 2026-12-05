param(
    [string] $ConfigFilePath = (Join-Path $PSScriptRoot '..\..\cliff.toml')
)

$ErrorActionPreference = 'Stop'
$repositoryRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$configPath = (Resolve-Path $ConfigFilePath -ErrorAction SilentlyContinue).Path
if (-not $configPath) {
    throw "git-cliff configuration was not found: '$ConfigFilePath'."
}

$fixtureRoot = Join-Path ([System.IO.Path]::GetTempPath()) ('gamebook-git-cliff-' + [guid]::NewGuid().ToString('N'))
$fixtureCreated = $false

function Invoke-Git {
    param([string] $Path, [string[]] $GitArguments)

    $output = & git -C $Path @GitArguments 2>&1
    if ($LASTEXITCODE -ne 0) {
        throw "git $($GitArguments -join ' ') failed ($LASTEXITCODE): $($output -join "`n")"
    }
}

function Add-Commit {
    param([string] $Path, [string] $Message, [string] $Body)

    $arguments = @('commit', '--allow-empty', '-m', $Message)
    if ($Body) {
        $arguments += @('-m', $Body)
    }
    Invoke-Git $Path $arguments
}

function Get-Notes {
    param([string] $Path, [string] $Range)

    Push-Location $Path
    try {
        $output = & git-cliff $Range --config $configPath 2>&1
        if ($LASTEXITCODE -ne 0) {
            throw "git-cliff failed for range '$Range' ($LASTEXITCODE): $($output -join "`n")"
        }
        return $output -join "`n"
    }
    finally {
        Pop-Location
    }
}

function Assert-Contains {
    param([string] $Text, [string] $Expected, [string] $Description)

    if (-not $Text.Contains($Expected, [StringComparison]::OrdinalIgnoreCase)) {
        throw "${Description}: expected notes to contain '$Expected'.`n$Text"
    }
}

function Assert-Omits {
    param([string] $Text, [string] $Unexpected, [string] $Description)

    if ($Text.Contains($Unexpected, [StringComparison]::OrdinalIgnoreCase)) {
        throw "${Description}: expected notes to omit '$Unexpected'.`n$Text"
    }
}

try {
    $fixtureCreated = $true
    New-Item -ItemType Directory -Path $fixtureRoot | Out-Null
    Invoke-Git $fixtureRoot @('init', '--initial-branch=main')
    Invoke-Git $fixtureRoot @('config', 'user.name', 'GitCliff Fixture')
    Invoke-Git $fixtureRoot @('config', 'user.email', 'git-cliff-fixture@example.invalid')
    Add-Commit $fixtureRoot 'chore: initialize fixture' ''
    Invoke-Git $fixtureRoot @('tag', 'v0.1.0')

    Add-Commit $fixtureRoot 'feat(reader): Add dashboard filters' ''
    Add-Commit $fixtureRoot 'fix(reader): Repair rendering' ''
    Add-Commit $fixtureRoot 'perf(reader): Speed up entry loading' ''
    Add-Commit $fixtureRoot 'revert: Restore previous reader behavior' ''
    Add-Commit $fixtureRoot 'refactor!: Replace the legacy route API' 'BREAKING CHANGE: Route callers must migrate.'
    Add-Commit $fixtureRoot 'refactor: Remove the legacy route alias' 'BREAKING CHANGE: Alias callers must migrate.'
    Add-Commit $fixtureRoot 'refactor: Simplify internal state' ''
    Add-Commit $fixtureRoot 'docs: Explain route migration' ''
    Add-Commit $fixtureRoot 'test: Cover route migration' ''
    Invoke-Git $fixtureRoot @('tag', 'v0.2.0-rc.1')

    Add-Commit $fixtureRoot 'feat(reader): Add live filters' ''
    Add-Commit $fixtureRoot 'fix(reader): Repair stable reader state' ''
    Invoke-Git $fixtureRoot @('tag', 'v0.2.0')

    $prereleaseNotes = Get-Notes $fixtureRoot 'v0.1.0..v0.2.0-rc.1'
    Assert-Contains $prereleaseNotes '0.2.0-rc.1' 'Prerelease range'
    Assert-Contains $prereleaseNotes 'Features' 'Prerelease range'
    Assert-Contains $prereleaseNotes 'Bug Fixes' 'Prerelease range'
    Assert-Contains $prereleaseNotes 'Performance' 'Prerelease range'
    Assert-Contains $prereleaseNotes 'Reverts' 'Prerelease range'
    Assert-Contains $prereleaseNotes 'Breaking Changes' 'Prerelease range'
    Assert-Contains $prereleaseNotes 'Add dashboard filters' 'Prerelease range'
    Assert-Contains $prereleaseNotes 'Repair rendering' 'Prerelease range'
    Assert-Contains $prereleaseNotes 'Speed up entry loading' 'Prerelease range'
    Assert-Contains $prereleaseNotes 'Replace the legacy route API' 'Prerelease range'
    Assert-Contains $prereleaseNotes 'Remove the legacy route alias' 'Prerelease range'
    Assert-Contains $prereleaseNotes '[**breaking**]' 'Prerelease range'
    Assert-Omits $prereleaseNotes 'Simplify internal state' 'Prerelease range'
    Assert-Omits $prereleaseNotes 'Explain route migration' 'Prerelease range'
    Assert-Omits $prereleaseNotes 'Cover route migration' 'Prerelease range'

    $stableNotes = Get-Notes $fixtureRoot 'v0.2.0-rc.1..v0.2.0'
    Assert-Contains $stableNotes '0.2.0]' 'Stable range'
    Assert-Contains $stableNotes 'Add live filters' 'Stable range'
    Assert-Contains $stableNotes 'Repair stable reader state' 'Stable range'
    Assert-Omits $stableNotes 'Add dashboard filters' 'Stable range'

    Write-Host "git-cliff $((& git-cliff --version) -join ' ') range assertions passed."
}
finally {
    if ($fixtureCreated -and (Test-Path -LiteralPath $fixtureRoot)) {
        Remove-Item -LiteralPath $fixtureRoot -Recurse -Force
    }
}
