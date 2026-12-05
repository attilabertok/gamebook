$ErrorActionPreference = 'Stop'

function Test-ReleaseArchive {
    param([string]$ArchivePath)

    if (-not (Test-Path -LiteralPath $ArchivePath -PathType Leaf)) {
        return $false
    }

    try {
        $archiveFile = Get-Item -LiteralPath $ArchivePath
        if ($archiveFile.Length -eq 0) {
            return $false
        }

        $archive = [System.IO.Compression.ZipFile]::OpenRead($ArchivePath)
        try {
            return $archive.Entries.Count -gt 0
        }
        finally {
            $archive.Dispose()
        }
    }
    catch {
        return $false
    }
}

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

    try {
        Compress-Archive -Path (Join-Path $desktopPublishPath '*') -DestinationPath $stagingDesktopArchive -CompressionLevel Optimal
    }
    catch {
        throw "Creating the Desktop archive failed: $($_.Exception.Message)"
    }
    if (-not (Test-ReleaseArchive -ArchivePath $stagingDesktopArchive)) {
        throw "Creating the Desktop archive failed: '$stagingDesktopArchive' is missing, empty, or not a valid ZIP."
    }

    try {
        Compress-Archive -Path (Join-Path $editorPublishPath '*') -DestinationPath $stagingEditorArchive -CompressionLevel Optimal
    }
    catch {
        throw "Creating the Editor archive failed: $($_.Exception.Message)"
    }
    if (-not (Test-ReleaseArchive -ArchivePath $stagingEditorArchive)) {
        throw "Creating the Editor archive failed: '$stagingEditorArchive' is missing, empty, or not a valid ZIP."
    }

    $releaseDirectory = Join-Path (Join-Path $repositoryRoot 'release') $semVer
    New-Item -ItemType Directory -Path $releaseDirectory -Force | Out-Null

    $desktopArchive = Join-Path $releaseDirectory "Gamebook.Desktop-$semVer.zip"
    $editorArchive = Join-Path $releaseDirectory "Gamebook.Editor-$semVer.zip"
    try {
        Move-Item -LiteralPath $stagingDesktopArchive -Destination $desktopArchive -Force
    }
    catch {
        throw "Placing the Desktop archive failed: $($_.Exception.Message)"
    }
    if (-not (Test-ReleaseArchive -ArchivePath $desktopArchive)) {
        throw "Placing the Desktop archive failed: '$desktopArchive' is missing, empty, or not a valid ZIP."
    }

    try {
        Move-Item -LiteralPath $stagingEditorArchive -Destination $editorArchive -Force
    }
    catch {
        throw "Placing the Editor archive failed: $($_.Exception.Message)"
    }
    if (-not (Test-ReleaseArchive -ArchivePath $editorArchive)) {
        throw "Placing the Editor archive failed: '$editorArchive' is missing, empty, or not a valid ZIP."
    }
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
