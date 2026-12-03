namespace Gamebook.Infrastructure.BookFiles.Upgrades;

public sealed class GamebookDatabaseUpgradeCanceledException(
    string databasePath,
    string backupPath,
    GamebookDatabaseUpgradeStage stage,
    OperationCanceledException cause)
    : OperationCanceledException($"Preparation of '{databasePath}' was canceled. The pre-upgrade backup is '{backupPath}'.", cause, cause.CancellationToken)
{
    public string DatabasePath { get; } = databasePath;

    public string BackupPath { get; } = backupPath;

    public GamebookDatabaseUpgradeStage Stage { get; } = stage;
}
