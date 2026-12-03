namespace Gamebook.Infrastructure.BookFiles.Upgrades;

public enum GamebookDatabaseUpgradeStage
{
    Ownership,
    Backup,
    Migration,
    Validation,
}
