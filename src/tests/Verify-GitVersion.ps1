param(
    [string] $PolicyFilePath
)

$ErrorActionPreference = 'Stop'
$repositoryRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$policyPath = if ($PolicyFilePath) { (Resolve-Path $PolicyFilePath).Path } else { $null }
$fixtureRoot = Join-Path ([System.IO.Path]::GetTempPath()) ('gamebook-gitversion-fixture-' + [guid]::NewGuid().ToString('N'))
$fixtureCreated = $false

function Invoke-Git {
    param([string] $Path, [string[]] $GitArguments)

    $output = & git -C $Path @GitArguments 2>&1
    if ($LASTEXITCODE -ne 0) {
        throw "git $($GitArguments -join ' ') failed ($LASTEXITCODE): $($output -join "`n")"
    }
}

function New-Fixture {
    param([string] $Name)

    $path = Join-Path $fixtureRoot $Name
    New-Item -ItemType Directory -Path $path | Out-Null
    Invoke-Git $path @('init', '--initial-branch=main')
    Invoke-Git $path @('config', 'user.name', 'GitVersion Fixture')
    Invoke-Git $path @('config', 'user.email', 'gitversion-fixture@example.invalid')
    if ($policyPath) {
        Copy-Item -LiteralPath $policyPath -Destination (Join-Path $path 'GitVersion.yml')
    }
    Invoke-Git $path @('commit', '--allow-empty', '-m', 'chore: initialize fixture')
    return $path
}

function Add-Commit {
    param([string] $Path, [string] $Message, [string] $Body)

    $arguments = @('commit', '--allow-empty', '-m', $Message)
    if ($Body) {
        $arguments += @('-m', $Body)
    }
    Invoke-Git $Path $arguments
}

function Get-Version {
    param([string] $Path)

    Push-Location $repositoryRoot
    $previousDoNotTrack = $env:DO_NOT_TRACK
    try {
        $env:DO_NOT_TRACK = '1'
        $output = & dotnet tool run dotnet-gitversion -- --show-variable SemVer --target-path $Path 2>&1
        if ($LASTEXITCODE -ne 0) {
            throw "GitVersion failed ($LASTEXITCODE) for ${Path}: $($output -join "`n")"
        }
        return ($output -join "`n").Trim()
    }
    finally {
        $env:DO_NOT_TRACK = $previousDoNotTrack
        Pop-Location
    }
}

function Assert-Alpha {
    param([string] $Path, [string] $Target, [string] $Scenario)

    $version = Get-Version $Path
    if ($version -notmatch "^$([regex]::Escape($Target))-alpha\.(\d+)$") {
        throw "${Scenario}: expected $Target-alpha.N, got '$version'."
    }
    Write-Host "${Scenario}: $version"
    return [long] $Matches[1]
}

function Assert-Stable {
    param([string] $Path, [string] $Expected)

    $version = Get-Version $Path
    if ($version -cne $Expected) {
        throw "Tag on HEAD: expected '$Expected', got '$version'."
    }
    Write-Host "Tag on HEAD: $version"
}

try {
    New-Item -ItemType Directory -Path $fixtureRoot | Out-Null
    $fixtureCreated = $true
    $pre = New-Fixture 'pre-release'
    Add-Commit $pre 'feat: first feature'
    $first = Assert-Alpha $pre '0.1.0' 'First untagged feature'
    Add-Commit $pre 'feat!: breaking feature'
    $second = Assert-Alpha $pre '0.1.0' 'Untagged breaking feature'
    if ($second -le $first) { throw 'Untagged prerelease number did not increase.' }

    $fix = New-Fixture 'fix'
    Invoke-Git $fix @('tag', 'v0.1.0')
    Assert-Stable $fix '0.1.0'
    Add-Commit $fix 'fix: repair behavior'
    $null = Assert-Alpha $fix '0.1.1' 'Fix after tag'
    Add-Commit $fix 'docs: document repair'
    $null = Assert-Alpha $fix '0.1.1' 'Documentation after fix'

    $feature = New-Fixture 'features'
    Invoke-Git $feature @('tag', 'v0.1.0')
    Add-Commit $feature 'feat: first feature'
    $first = Assert-Alpha $feature '0.2.0' 'First feature after tag'
    Add-Commit $feature 'feat: second feature'
    $second = Assert-Alpha $feature '0.2.0' 'Second feature after tag'
    if ($second -le $first) { throw 'Feature prerelease number did not increase.' }
    Add-Commit $feature 'fix: repair feature'
    $null = Assert-Alpha $feature '0.2.0' 'Fix after features'
    Invoke-Git $feature @('checkout', '-b', 'docs-update')
    Add-Commit $feature 'docs: update guide'
    Invoke-Git $feature @('checkout', 'main')
    Invoke-Git $feature @('merge', '--no-ff', 'docs-update', '-m', 'docs: merge documentation')
    $null = Assert-Alpha $feature '0.2.0' 'Documentation merge after features'

    foreach ($case in @('marker', 'footer')) {
        $breaking = New-Fixture $case
        Invoke-Git $breaking @('tag', 'v0.1.0')
        if ($case -eq 'marker') {
            Add-Commit $breaking 'refactor!: change behavior'
        }
        else {
            Add-Commit $breaking 'refactor: change behavior' "Additional explanation.`n`nBREAKING CHANGE: incompatible behavior"
        }
        $null = Assert-Alpha $breaking '0.2.0' "Breaking $case after tag"
    }

    $stable = New-Fixture 'stable'
    Invoke-Git $stable @('tag', 'v1.0.0')
    Assert-Stable $stable '1.0.0'

    $branch = New-Fixture 'feature-branch'
    Invoke-Git $branch @('checkout', '-b', 'feature/versioned-release')
    Invoke-Git $branch @('tag', 'v0.1.0')
    Assert-Stable $branch '0.1.0'
    Add-Commit $branch 'feat: add behavior'
    $first = Assert-Alpha $branch '0.2.0' 'Feature branch after tag'
    Add-Commit $branch 'docs: document behavior'
    $second = Assert-Alpha $branch '0.2.0' 'Feature branch subsequent build'
    if ($second -le $first) { throw 'Feature branch prerelease number did not increase.' }

    foreach ($branchName in @('bugfix/sample', 'release/1.0', 'hotfix/sample', 'topic/sample', 'develop', 'pull/42', 'support/1.x')) {
        $branch = New-Fixture ('branch-' + ($branchName -replace '[^a-zA-Z0-9-]', '-'))
        Invoke-Git $branch @('checkout', '-b', $branchName)
        $null = Assert-Alpha $branch '0.1.0' "Branch $branchName"
        Add-Commit $branch 'feat: add branch behavior'
        $first = Assert-Alpha $branch '0.1.0' "Branch $branchName feature"
        Add-Commit $branch 'docs: document branch behavior'
        $second = Assert-Alpha $branch '0.1.0' "Branch $branchName subsequent build"
        if ($second -le $first) { throw "Prerelease number did not increase on branch $branchName." }
    }

    Write-Host 'All GitVersion policy assertions passed.'
}
finally {
    if ($fixtureCreated -and (Test-Path -LiteralPath $fixtureRoot)) {
        Remove-Item -LiteralPath $fixtureRoot -Recurse -Force
    }
}
