$ErrorActionPreference = 'Stop'
$repositoryRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$fixtureRoot = Join-Path ([System.IO.Path]::GetTempPath()) ('gamebook-release-packaging-' + [guid]::NewGuid().ToString('N'))
$fixtureCreated = $false

function Invoke-FixtureGit {
    param([string] $Path, [string[]] $GitArguments)

    $output = & git -C $Path @GitArguments 2>&1
    if ($LASTEXITCODE -ne 0) {
        throw "git $($GitArguments -join ' ') failed ($LASTEXITCODE): $($output -join "`n")"
    }
}

function Invoke-Packaging {
    param([string] $ScriptPath)

    $output = & pwsh -NoProfile -File $ScriptPath 2>&1
    return [pscustomobject]@{
        ExitCode = $LASTEXITCODE
        Output = $output -join "`n"
    }
}

function Read-ZipEntry {
    param([string] $ArchivePath, [string] $EntryName)

    $archive = [System.IO.Compression.ZipFile]::OpenRead($ArchivePath)
    try {
        $entry = $archive.GetEntry($EntryName)
        if ($null -eq $entry) {
            throw "Archive '$ArchivePath' does not contain '$EntryName'."
        }

        $reader = [System.IO.StreamReader]::new($entry.Open())
        try {
            return $reader.ReadToEnd()
        }
        finally {
            $reader.Dispose()
        }
    }
    finally {
        $archive.Dispose()
    }
}

try {
    $fixtureCreated = $true
    $toolsDirectory = Join-Path $fixtureRoot 'tools'
    $desktopDirectory = Join-Path $fixtureRoot 'src\Gamebook.Desktop'
    $editorDirectory = Join-Path $fixtureRoot 'src\Gamebook.Editor'
    $shimDirectory = Join-Path $fixtureRoot 'test-shims'
    New-Item -ItemType Directory -Path $toolsDirectory, $desktopDirectory, $editorDirectory, $shimDirectory -Force | Out-Null

    $packagingScript = Join-Path $repositoryRoot 'tools\Publish-Release.ps1'
    $fixtureScript = Join-Path $toolsDirectory 'Publish-Release.ps1'
    Copy-Item -LiteralPath $packagingScript -Destination $fixtureScript
    Set-Content -LiteralPath (Join-Path $desktopDirectory 'Gamebook.Desktop.csproj') -Value 'desktop-original'
    Set-Content -LiteralPath (Join-Path $editorDirectory 'Gamebook.Editor.csproj') -Value 'editor-original'
    Set-Content -LiteralPath (Join-Path $fixtureRoot '.gitignore') -Value '/release/'

    $dotnetMock = @'
param([Parameter(ValueFromRemainingArguments = $true)][string[]] $Arguments)
$ErrorActionPreference = 'Stop'

if ($Arguments[0] -eq 'gitversion') {
    Write-Output '1.2.3-alpha.1'
    exit 0
}

if ($Arguments[0] -ne 'publish') {
    Write-Error "Unexpected dotnet command: $($Arguments -join ' ')"
    exit 2
}

$projectPath = $Arguments[1]
$outputIndex = [Array]::IndexOf($Arguments, '--output')
if ($outputIndex -lt 0 -or $outputIndex + 1 -ge $Arguments.Count) {
    Write-Error 'Missing publish output path.'
    exit 3
}

$outputPath = $Arguments[$outputIndex + 1]
New-Item -ItemType Directory -Path $outputPath -Force | Out-Null
Set-Content -LiteralPath (Join-Path $outputPath 'source.txt') -Value (Get-Content -LiteralPath $projectPath -Raw)

if ($projectPath -like '*Gamebook.Desktop.csproj' -and $env:GAMEBOOK_TEST_MUTATE_SOURCE) {
    Set-Content -LiteralPath $env:GAMEBOOK_TEST_MUTATE_SOURCE -Value $env:GAMEBOOK_TEST_MUTATED_TEXT
}
elseif ($projectPath -like '*Gamebook.Editor.csproj' -and $env:GAMEBOOK_TEST_MUTATE_SOURCE) {
    if (-not $env:GAMEBOOK_TEST_PERSIST_SOURCE) {
        Set-Content -LiteralPath $env:GAMEBOOK_TEST_MUTATE_SOURCE -Value $env:GAMEBOOK_TEST_ORIGINAL_TEXT
    }
}

if ($projectPath -like '*Gamebook.Desktop.csproj' -and $env:GAMEBOOK_TEST_MOVE_BRANCH) {
    & git -C $env:GAMEBOOK_TEST_MOVE_BRANCH switch -c packaging-test-moved 2>&1 | Out-Null
    if ($LASTEXITCODE -ne 0) {
        Write-Error 'Could not move the fixture branch during packaging.'
        exit 4
    }
}
'@
    Set-Content -LiteralPath (Join-Path $shimDirectory 'dotnet-mock.ps1') -Value $dotnetMock
    Set-Content -LiteralPath (Join-Path $shimDirectory 'dotnet.cmd') -Value '@echo off
pwsh -NoProfile -File "%~dp0dotnet-mock.ps1" %*
exit /b %ERRORLEVEL%'

    Invoke-FixtureGit $fixtureRoot @('init', '--initial-branch=main')
    Invoke-FixtureGit $fixtureRoot @('config', 'user.name', 'Release Packaging Fixture')
    Invoke-FixtureGit $fixtureRoot @('config', 'user.email', 'release-packaging-fixture@example.invalid')
    Invoke-FixtureGit $fixtureRoot @('add', '--all')
    Invoke-FixtureGit $fixtureRoot @('commit', '-m', 'chore: initialize fixture')

    $previousPath = $env:PATH
    $env:PATH = "$shimDirectory;$previousPath"
    try {
        $semVer = '1.2.3-alpha.1'
        $untrackedPath = Join-Path $fixtureRoot 'untracked.txt'
        Set-Content -LiteralPath $untrackedPath -Value 'dirty'
        $dirty = Invoke-Packaging $fixtureScript
        if ($dirty.ExitCode -eq 0 -or $dirty.Output -notmatch 'dirty working tree') {
            throw "A dirty checkout was not rejected before packaging. Exit code: $($dirty.ExitCode). Output: $($dirty.Output)"
        }
        if ($dirty.Output -match 'Release .* packaged:' -or (Test-Path -LiteralPath (Join-Path $fixtureRoot 'release'))) {
            throw 'The dirty-checkout failure emitted success output or created release artifacts.'
        }
        Remove-Item -LiteralPath $untrackedPath -Force

        $identity = "$([System.IO.Path]::GetFullPath($fixtureRoot).ToUpperInvariant())|$semVer"
        $token = [Convert]::ToHexString([System.Security.Cryptography.SHA256]::HashData([System.Text.Encoding]::UTF8.GetBytes($identity)))
        $mutexName = "Global\GamebookReleasePromotion-$token"
        $mutex = [System.Threading.Mutex]::new($false, $mutexName)
        $mutexOwned = $false
        try {
            $mutexOwned = $mutex.WaitOne(0)
            if (-not $mutexOwned) {
                throw 'Could not acquire the release-promotion lock for the collision test.'
            }

            $collision = Invoke-Packaging $fixtureScript
            if ($collision.ExitCode -eq 0 -or $collision.Output -notmatch 'owns the promotion lock') {
                throw "A concurrent same-version promotion was not rejected. Exit code: $($collision.ExitCode). Output: $($collision.Output)"
            }
            if ($collision.Output -match 'Release .* packaged:' -or (Test-Path -LiteralPath (Join-Path $fixtureRoot 'release'))) {
                throw 'The lock-collision failure emitted success output or created release artifacts.'
            }
        }
        finally {
            if ($mutexOwned) {
                $mutex.ReleaseMutex()
            }
            $mutex.Dispose()
        }

        $editorProject = Join-Path $editorDirectory 'Gamebook.Editor.csproj'
        $env:GAMEBOOK_TEST_MUTATE_SOURCE = $editorProject
        $env:GAMEBOOK_TEST_ORIGINAL_TEXT = 'editor-original'
        $env:GAMEBOOK_TEST_MUTATED_TEXT = 'editor-mutated-during-desktop-publish'
        $env:GAMEBOOK_TEST_PERSIST_SOURCE = '1'
        $persistentDirty = Invoke-Packaging $fixtureScript
        if ($persistentDirty.ExitCode -eq 0 -or $persistentDirty.Output -notmatch 'working tree changed during packaging') {
            throw "A persistent source edit was not rejected before promotion. Exit code: $($persistentDirty.ExitCode). Output: $($persistentDirty.Output)"
        }
        if ($persistentDirty.Output -match 'Release .* packaged:' -or (Test-Path -LiteralPath (Join-Path $fixtureRoot 'release'))) {
            throw 'The changed-working-tree failure emitted success output or created release artifacts.'
        }
        Set-Content -LiteralPath $editorProject -Value 'editor-original'
        Remove-Item Env:\GAMEBOOK_TEST_PERSIST_SOURCE -ErrorAction SilentlyContinue
        Remove-Item Env:\GAMEBOOK_TEST_MUTATE_SOURCE -ErrorAction SilentlyContinue

        $env:GAMEBOOK_TEST_MOVE_BRANCH = $fixtureRoot
        $movedBranch = Invoke-Packaging $fixtureScript
        if ($movedBranch.ExitCode -eq 0 -or $movedBranch.Output -notmatch 'source branch changed from') {
            throw "A branch move during packaging was not rejected. Exit code: $($movedBranch.ExitCode). Output: $($movedBranch.Output)"
        }
        if ($movedBranch.Output -match 'Release .* packaged:' -or (Test-Path -LiteralPath (Join-Path $fixtureRoot 'release'))) {
            throw 'The moved-branch failure emitted success output or created release artifacts.'
        }
        Remove-Item Env:\GAMEBOOK_TEST_MOVE_BRANCH -ErrorAction SilentlyContinue
        Invoke-FixtureGit $fixtureRoot @('switch', 'main')

        $success = Invoke-Packaging $fixtureScript
        if ($success.ExitCode -ne 0 -or $success.Output -notmatch "Release $semVer packaged:") {
            throw "Clean fixture packaging failed. Exit code: $($success.ExitCode). Output: $($success.Output)"
        }

        $releaseDirectory = Join-Path (Join-Path $fixtureRoot 'release') $semVer
        $desktopArchive = Join-Path $releaseDirectory "Gamebook.Desktop-$semVer.zip"
        $editorArchive = Join-Path $releaseDirectory "Gamebook.Editor-$semVer.zip"
        if ((Read-ZipEntry $desktopArchive 'source.txt') -notmatch 'desktop-original') {
            throw 'Desktop publish did not use the committed source snapshot.'
        }
        if ((Read-ZipEntry $editorArchive 'source.txt') -notmatch 'editor-original') {
            throw 'Editor publish observed a source mutation made during Desktop publish.'
        }
        if ((Get-Content -LiteralPath $editorProject -Raw) -notmatch 'editor-original') {
            throw 'The source mutation harness did not restore the fixture checkout.'
        }
    }
    finally {
        $env:PATH = $previousPath
        Remove-Item Env:\GAMEBOOK_TEST_MUTATE_SOURCE -ErrorAction SilentlyContinue
        Remove-Item Env:\GAMEBOOK_TEST_ORIGINAL_TEXT -ErrorAction SilentlyContinue
        Remove-Item Env:\GAMEBOOK_TEST_MUTATED_TEXT -ErrorAction SilentlyContinue
        Remove-Item Env:\GAMEBOOK_TEST_PERSIST_SOURCE -ErrorAction SilentlyContinue
        Remove-Item Env:\GAMEBOOK_TEST_MOVE_BRANCH -ErrorAction SilentlyContinue
    }

    Write-Host 'Release packaging verification passed.'
}
finally {
    if ($fixtureCreated -and (Test-Path -LiteralPath $fixtureRoot)) {
        Remove-Item -LiteralPath $fixtureRoot -Recurse -Force
    }
}
