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

function Get-ReleasePromotionMutexName {
    param(
        [string]$RepositoryRoot,
        [string]$SemVer
    )

    $hasher = [System.Security.Cryptography.SHA256]::Create()
    try {
        $identity = "$([System.IO.Path]::GetFullPath($RepositoryRoot).ToUpperInvariant())|$SemVer"
        $token = [Convert]::ToHexString($hasher.ComputeHash([System.Text.Encoding]::UTF8.GetBytes($identity)))
    }
    finally {
        $hasher.Dispose()
    }

    return "Global\GamebookReleasePromotion-$token"
}

function Restore-PreviousReleaseArchive {
    param(
        [string]$ArchivePath,
        [string]$BackupPath,
        [string]$Description,
        [bool]$PreviouslyExisted,
        [System.Collections.Generic.List[string]]$RollbackErrors
    )

    try {
        if ($PreviouslyExisted) {
            Copy-Item -LiteralPath $BackupPath -Destination $ArchivePath -Force -ErrorAction Stop
            $backupHash = (Get-FileHash -LiteralPath $BackupPath -Algorithm SHA256 -ErrorAction Stop).Hash
            $restoredHash = (Get-FileHash -LiteralPath $ArchivePath -Algorithm SHA256 -ErrorAction Stop).Hash
            if ($restoredHash -ne $backupHash) {
                throw 'Restored archive contents do not match the saved copy.'
            }
        }
        elseif (Test-Path -LiteralPath $ArchivePath) {
            if (-not (Test-Path -LiteralPath $ArchivePath -PathType Leaf)) {
                throw 'The target exists but is not a file, so it was not removed.'
            }

            Remove-Item -LiteralPath $ArchivePath -Force -ErrorAction Stop
            if (Test-Path -LiteralPath $ArchivePath) {
                throw 'The newly created archive still exists after removal.'
            }
        }
    }
    catch {
        $RollbackErrors.Add("$Description rollback failed: $($_.Exception.Message)")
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
$promotionMutex = $null
$promotionMutexOwned = $false
$primaryError = $null
$cleanupErrors = [System.Collections.Generic.List[string]]::new()

try {
    Push-Location -LiteralPath $repositoryRoot
    $locationPushed = $true

    $workingTreeStatus = @(& git -C $repositoryRoot status --porcelain --untracked-files=all)
    $gitStatusExitCode = $LASTEXITCODE
    if ($gitStatusExitCode -ne 0) {
        throw "Cannot verify the working tree is clean (git status exited with code $gitStatusExitCode)."
    }

    if ($workingTreeStatus.Count -gt 0) {
        $statusDetails = $workingTreeStatus -join [Environment]::NewLine
        throw "Cannot package from a dirty working tree. Commit or remove all tracked and untracked changes so release artifacts correspond to the reported commit. git status reported: $statusDetails"
    }

    $sourceCommitOutput = & git -C $repositoryRoot rev-parse HEAD 2>&1
    $sourceCommitExitCode = $LASTEXITCODE
    if ($sourceCommitExitCode -ne 0) {
        throw "Cannot capture the source commit (git exited with code $sourceCommitExitCode): $($sourceCommitOutput -join ' ')"
    }

    $sourceCommit = ($sourceCommitOutput -join '').Trim()
    $sourceBranchOutput = & git -C $repositoryRoot branch --show-current 2>&1
    $sourceBranchExitCode = $LASTEXITCODE
    if ($sourceBranchExitCode -ne 0) {
        throw "Cannot capture the source branch (git exited with code $sourceBranchExitCode): $($sourceBranchOutput -join ' ')"
    }

    $sourceBranch = ($sourceBranchOutput -join '').Trim()
    New-Item -ItemType Directory -Path $temporaryRoot | Out-Null
    $temporaryRootCreated = $true

    $sourceSnapshot = Join-Path $temporaryRoot 'Source'
    $cloneOutput = & git clone --no-local --no-hardlinks --no-checkout $repositoryRoot $sourceSnapshot 2>&1
    $cloneExitCode = $LASTEXITCODE
    if ($cloneExitCode -ne 0) {
        throw "Could not create an immutable source snapshot (git exited with code $cloneExitCode): $($cloneOutput -join ' ')"
    }

    if ([string]::IsNullOrWhiteSpace($sourceBranch)) {
        $checkoutOutput = & git -C $sourceSnapshot checkout --detach $sourceCommit 2>&1
    }
    else {
        $checkoutOutput = & git -C $sourceSnapshot checkout -B $sourceBranch $sourceCommit 2>&1
    }
    $checkoutExitCode = $LASTEXITCODE
    if ($checkoutExitCode -ne 0) {
        throw "Could not check out source commit '$sourceCommit' in the immutable snapshot (git exited with code $checkoutExitCode): $($checkoutOutput -join ' ')"
    }

    $snapshotCommitOutput = & git -C $sourceSnapshot rev-parse HEAD 2>&1
    $snapshotCommitExitCode = $LASTEXITCODE
    if ($snapshotCommitExitCode -ne 0) {
        throw "Cannot verify the immutable snapshot commit (git exited with code $snapshotCommitExitCode): $($snapshotCommitOutput -join ' ')"
    }
    $snapshotCommit = ($snapshotCommitOutput -join '').Trim()
    if ($snapshotCommit -cne $sourceCommit) {
        throw "The immutable source snapshot resolved to '$snapshotCommit' instead of '$sourceCommit'."
    }

    $semVerOutput = & dotnet gitversion --show-variable SemVer --target-path $sourceSnapshot
    $gitVersionExitCode = $LASTEXITCODE
    if ($gitVersionExitCode -ne 0) {
        throw "GitVersion SemVer calculation failed (dotnet exited with code $gitVersionExitCode). Ensure the local GitVersion.Tool is restored."
    }

    $semVer = ($semVerOutput -join '').Trim()
    if ([string]::IsNullOrWhiteSpace($semVer) -or $semVer -notmatch '^\d+\.\d+\.\d+(?:-[0-9A-Za-z.-]+)?$') {
        throw "GitVersion returned an invalid SemVer value: '$semVer'."
    }

    $mutexName = Get-ReleasePromotionMutexName -RepositoryRoot $repositoryRoot -SemVer $semVer
    $promotionMutex = [System.Threading.Mutex]::new($false, $mutexName)
    try {
        $promotionMutexOwned = $promotionMutex.WaitOne(0)
    }
    catch [System.Threading.AbandonedMutexException] {
        $promotionMutexOwned = $true
    }

    if (-not $promotionMutexOwned) {
        throw "Another release packaging process owns the promotion lock for '$semVer' in '$repositoryRoot'. Try again after that process finishes."
    }

    $desktopPublishPath = Join-Path $temporaryRoot 'Desktop'
    $editorPublishPath = Join-Path $temporaryRoot 'Editor'
    $stagingDesktopArchive = Join-Path $temporaryRoot "Gamebook.Desktop-$semVer.zip"
    $stagingEditorArchive = Join-Path $temporaryRoot "Gamebook.Editor-$semVer.zip"

    $desktopProject = Join-Path $sourceSnapshot 'src\Gamebook.Desktop\Gamebook.Desktop.csproj'
    $desktopPublishOutput = & dotnet publish $desktopProject --configuration Release --output $desktopPublishPath 2>&1
    $desktopPublishExitCode = $LASTEXITCODE
    if ($desktopPublishExitCode -ne 0) {
        $desktopPublishOutput | ForEach-Object { Write-Output $_ }
        throw "Publishing Gamebook.Desktop failed (dotnet exited with code $desktopPublishExitCode)."
    }

    $editorProject = Join-Path $sourceSnapshot 'src\Gamebook.Editor\Gamebook.Editor.csproj'
    $editorPublishOutput = & dotnet publish $editorProject --configuration Release --output $editorPublishPath 2>&1
    $editorPublishExitCode = $LASTEXITCODE
    if ($editorPublishExitCode -ne 0) {
        $editorPublishOutput | ForEach-Object { Write-Output $_ }
        throw "Publishing Gamebook.Editor failed (dotnet exited with code $editorPublishExitCode)."
    }

    try {
        Compress-Archive -Path (Join-Path $desktopPublishPath '*') -DestinationPath $stagingDesktopArchive -CompressionLevel Optimal -ErrorAction Stop
    }
    catch {
        throw "Creating the Desktop archive failed: $($_.Exception.Message)"
    }
    if (-not (Test-ReleaseArchive -ArchivePath $stagingDesktopArchive)) {
        throw "Creating the Desktop archive failed: '$stagingDesktopArchive' is missing, empty, or not a valid ZIP."
    }

    try {
        Compress-Archive -Path (Join-Path $editorPublishPath '*') -DestinationPath $stagingEditorArchive -CompressionLevel Optimal -ErrorAction Stop
    }
    catch {
        throw "Creating the Editor archive failed: $($_.Exception.Message)"
    }
    if (-not (Test-ReleaseArchive -ArchivePath $stagingEditorArchive)) {
        throw "Creating the Editor archive failed: '$stagingEditorArchive' is missing, empty, or not a valid ZIP."
    }

    $currentCommitOutput = & git -C $repositoryRoot rev-parse HEAD 2>&1
    $currentCommitExitCode = $LASTEXITCODE
    if ($currentCommitExitCode -ne 0) {
        throw "Cannot re-verify the source commit before promotion (git exited with code $currentCommitExitCode): $($currentCommitOutput -join ' ')"
    }
    $currentCommit = ($currentCommitOutput -join '').Trim()
    if ($currentCommit -cne $sourceCommit) {
        throw "The source checkout moved from '$sourceCommit' to '$currentCommit' during packaging; refusing to promote artifacts."
    }

    $currentBranchOutput = & git -C $repositoryRoot branch --show-current 2>&1
    $currentBranchExitCode = $LASTEXITCODE
    if ($currentBranchExitCode -ne 0) {
        throw "Cannot re-verify the source branch before promotion (git exited with code $currentBranchExitCode): $($currentBranchOutput -join ' ')"
    }
    $currentBranch = ($currentBranchOutput -join '').Trim()
    if ($currentBranch -cne $sourceBranch) {
        throw "The source branch changed from '$sourceBranch' to '$currentBranch' during packaging; refusing to promote artifacts."
    }

    $currentWorkingTreeStatus = @(& git -C $repositoryRoot status --porcelain --untracked-files=all)
    $currentStatusExitCode = $LASTEXITCODE
    if ($currentStatusExitCode -ne 0) {
        throw "Cannot re-verify the working tree before promotion (git status exited with code $currentStatusExitCode)."
    }
    if ($currentWorkingTreeStatus.Count -gt 0) {
        $statusDetails = $currentWorkingTreeStatus -join [Environment]::NewLine
        throw "The source working tree changed during packaging; refusing to promote artifacts. git status reported: $statusDetails"
    }

    $releaseDirectory = Join-Path (Join-Path $repositoryRoot 'release') $semVer
    New-Item -ItemType Directory -Path $releaseDirectory -Force | Out-Null

    $desktopArchive = Join-Path $releaseDirectory "Gamebook.Desktop-$semVer.zip"
    $editorArchive = Join-Path $releaseDirectory "Gamebook.Editor-$semVer.zip"
    $desktopBackup = Join-Path $temporaryRoot 'Previous-Gamebook.Desktop.zip'
    $editorBackup = Join-Path $temporaryRoot 'Previous-Gamebook.Editor.zip'
    $desktopPreviouslyExisted = Test-Path -LiteralPath $desktopArchive
    $editorPreviouslyExisted = Test-Path -LiteralPath $editorArchive

    if ($desktopPreviouslyExisted -and -not (Test-Path -LiteralPath $desktopArchive -PathType Leaf)) {
        throw "Cannot replace Desktop archive: '$desktopArchive' exists but is not a file."
    }
    if ($editorPreviouslyExisted -and -not (Test-Path -LiteralPath $editorArchive -PathType Leaf)) {
        throw "Cannot replace Editor archive: '$editorArchive' exists but is not a file."
    }

    if ($desktopPreviouslyExisted) {
        try {
            $desktopOriginalHash = (Get-FileHash -LiteralPath $desktopArchive -Algorithm SHA256 -ErrorAction Stop).Hash
            Copy-Item -LiteralPath $desktopArchive -Destination $desktopBackup -ErrorAction Stop
            $desktopBackupHash = (Get-FileHash -LiteralPath $desktopBackup -Algorithm SHA256 -ErrorAction Stop).Hash
            if ($desktopBackupHash -ne $desktopOriginalHash) {
                throw 'Backup contents do not match the existing archive.'
            }
        }
        catch {
            throw "Could not preserve the previous Desktop archive '$desktopArchive': $($_.Exception.Message)"
        }
    }
    if ($editorPreviouslyExisted) {
        try {
            $editorOriginalHash = (Get-FileHash -LiteralPath $editorArchive -Algorithm SHA256 -ErrorAction Stop).Hash
            Copy-Item -LiteralPath $editorArchive -Destination $editorBackup -ErrorAction Stop
            $editorBackupHash = (Get-FileHash -LiteralPath $editorBackup -Algorithm SHA256 -ErrorAction Stop).Hash
            if ($editorBackupHash -ne $editorOriginalHash) {
                throw 'Backup contents do not match the existing archive.'
            }
        }
        catch {
            throw "Could not preserve the previous Editor archive '$editorArchive': $($_.Exception.Message)"
        }
    }

    $rollbackErrors = [System.Collections.Generic.List[string]]::new()
    try {
        try {
            Move-Item -LiteralPath $stagingDesktopArchive -Destination $desktopArchive -Force -ErrorAction Stop
        }
        catch {
            throw "Placing the Desktop archive failed: $($_.Exception.Message)"
        }
        if (-not (Test-ReleaseArchive -ArchivePath $desktopArchive)) {
            throw "Placing the Desktop archive failed: '$desktopArchive' is missing, empty, or not a valid ZIP."
        }

        try {
            Move-Item -LiteralPath $stagingEditorArchive -Destination $editorArchive -Force -ErrorAction Stop
        }
        catch {
            throw "Placing the Editor archive failed: $($_.Exception.Message)"
        }
        if (-not (Test-ReleaseArchive -ArchivePath $editorArchive)) {
            throw "Placing the Editor archive failed: '$editorArchive' is missing, empty, or not a valid ZIP."
        }
    }
    catch {
        $promotionError = $_.Exception
        Restore-PreviousReleaseArchive -ArchivePath $desktopArchive -BackupPath $desktopBackup -Description 'Desktop archive' -PreviouslyExisted $desktopPreviouslyExisted -RollbackErrors $rollbackErrors
        Restore-PreviousReleaseArchive -ArchivePath $editorArchive -BackupPath $editorBackup -Description 'Editor archive' -PreviouslyExisted $editorPreviouslyExisted -RollbackErrors $rollbackErrors

        if ($rollbackErrors.Count -gt 0) {
            throw [System.InvalidOperationException]::new(
                "Archive promotion failed: $($promotionError.Message) Rollback errors: $($rollbackErrors -join ' ')",
                $promotionError
            )
        }

        throw [System.InvalidOperationException]::new(
            "Archive promotion failed: $($promotionError.Message) The previous named archive pair was restored; newly created names without a prior file were removed.",
            $promotionError
        )
    }
}
catch {
    $primaryError = $_
}
finally {
    try {
        if ($temporaryRootCreated) {
            try {
                Remove-Item -LiteralPath $temporaryRoot -Recurse -Force -ErrorAction Stop
            }
            catch {
                $cleanupErrors.Add("Temporary publish directory cleanup failed for '$temporaryRoot': $($_.Exception.Message)")
            }
        }
    }
    finally {
        try {
            if ($promotionMutexOwned) {
                try {
                    $promotionMutex.ReleaseMutex()
                }
                catch {
                    $cleanupErrors.Add("Promotion lock release failed: $($_.Exception.Message)")
                }
                finally {
                    $promotionMutexOwned = $false
                }
            }
        }
        finally {
            try {
                if ($null -ne $promotionMutex) {
                    $promotionMutex.Dispose()
                }
            }
            catch {
                $cleanupErrors.Add("Promotion lock disposal failed: $($_.Exception.Message)")
            }
            finally {
                if ($locationPushed) {
                    try {
                        Pop-Location
                    }
                    catch {
                        $cleanupErrors.Add("Working-directory restoration failed: $($_.Exception.Message)")
                    }
                }
            }
        }
    }
}

if ($null -ne $primaryError -or $cleanupErrors.Count -gt 0) {
    $errorMessages = [System.Collections.Generic.List[string]]::new()
    if ($null -ne $primaryError) {
        $errorMessages.Add("Release packaging failed: $($primaryError.Exception.Message)")
    }
    foreach ($cleanupError in $cleanupErrors) {
        $errorMessages.Add($cleanupError)
    }

    $innerException = if ($null -ne $primaryError) { $primaryError.Exception } else { $null }
    throw [System.InvalidOperationException]::new(($errorMessages -join ' '), $innerException)
}

Write-Output "Release $semVer packaged:"
Write-Output "  $desktopArchive"
Write-Output "  $editorArchive"
