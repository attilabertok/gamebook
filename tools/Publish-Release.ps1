$ErrorActionPreference = 'Stop'

$repositoryRoot = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$gitRootOutput = & git -C $repositoryRoot rev-parse --show-toplevel
$gitRootExitCode = $LASTEXITCODE
if ($gitRootExitCode -ne 0) {
    throw "Cannot package a release: '$repositoryRoot' is not a Git checkout (git exited with code $gitRootExitCode)."
}

$gitRoot = [System.IO.Path]::GetFullPath(($gitRootOutput | Select-Object -First 1).Trim())
$resolvedRepositoryRoot = [System.IO.Path]::GetFullPath($repositoryRoot)
if (-not [string]::Equals($gitRoot, $resolvedRepositoryRoot, [System.StringComparison]::OrdinalIgnoreCase)) {
    throw "Cannot package a release: '$repositoryRoot' is not the Git repository root '$gitRoot'."
}

$temporaryRoot = Join-Path ([System.IO.Path]::GetTempPath()) "Gamebook-Release-$([guid]::NewGuid().ToString('N'))"
$temporaryRootCreated = $false
$locationPushed = $false

try {
    Push-Location -LiteralPath $repositoryRoot
    $locationPushed = $true

    $semVerOutput = & dotnet gitversion --show-variable SemVer
    $gitVersionExitCode = $LASTEXITCODE
    if ($gitVersionExitCode -ne 0) {
        throw "GitVersion SemVer calculation failed (dotnet exited with code $gitVersionExitCode). Ensure the local GitVersion.Tool is restored."
    }

    $semVer = ($semVerOutput -join '').Trim()
    if ([string]::IsNullOrWhiteSpace($semVer) -or $semVer -notmatch '^\d+\.\d+\.\d+(?:-[0-9A-Za-z.-]+)?$') {
        throw "GitVersion returned an invalid SemVer value: '$semVer'."
    }

    New-Item -ItemType Directory -Path $temporaryRoot | Out-Null
    $temporaryRootCreated = $true

    $desktopPublishPath = Join-Path $temporaryRoot 'Desktop'
    $editorPublishPath = Join-Path $temporaryRoot 'Editor'
    $stagingDesktopArchive = Join-Path $temporaryRoot "Gamebook.Desktop-$semVer.zip"
    $stagingEditorArchive = Join-Path $temporaryRoot "Gamebook.Editor-$semVer.zip"

    $desktopProject = Join-Path $repositoryRoot 'src\Gamebook.Desktop\Gamebook.Desktop.csproj'
    $desktopPublishOutput = & dotnet publish $desktopProject --configuration Release --output $desktopPublishPath 2>&1
    $desktopPublishExitCode = $LASTEXITCODE
    if ($desktopPublishExitCode -ne 0) {
        $desktopPublishOutput | ForEach-Object { Write-Output $_ }
        throw "Publishing Gamebook.Desktop failed (dotnet exited with code $desktopPublishExitCode)."
    }

    $editorProject = Join-Path $repositoryRoot 'src\Gamebook.Editor\Gamebook.Editor.csproj'
    $editorPublishOutput = & dotnet publish $editorProject --configuration Release --output $editorPublishPath 2>&1
    $editorPublishExitCode = $LASTEXITCODE
    if ($editorPublishExitCode -ne 0) {
        $editorPublishOutput | ForEach-Object { Write-Output $_ }
        throw "Publishing Gamebook.Editor failed (dotnet exited with code $editorPublishExitCode)."
    }

    Compress-Archive -Path (Join-Path $desktopPublishPath '*') -DestinationPath $stagingDesktopArchive -CompressionLevel Optimal
    Compress-Archive -Path (Join-Path $editorPublishPath '*') -DestinationPath $stagingEditorArchive -CompressionLevel Optimal

    $releaseDirectory = Join-Path (Join-Path $repositoryRoot 'release') $semVer
    New-Item -ItemType Directory -Path $releaseDirectory -Force | Out-Null

    $desktopArchive = Join-Path $releaseDirectory "Gamebook.Desktop-$semVer.zip"
    $editorArchive = Join-Path $releaseDirectory "Gamebook.Editor-$semVer.zip"
    Move-Item -LiteralPath $stagingDesktopArchive -Destination $desktopArchive -Force
    Move-Item -LiteralPath $stagingEditorArchive -Destination $editorArchive -Force
}
finally {
    if ($temporaryRootCreated) {
        Remove-Item -LiteralPath $temporaryRoot -Recurse -Force -ErrorAction Stop
    }

    if ($locationPushed) {
        Pop-Location
    }
}

Write-Output "Release $semVer packaged:"
Write-Output "  $desktopArchive"
Write-Output "  $editorArchive"
