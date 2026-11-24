namespace Gamebook.Infrastructure.Persistence;

public enum GamebookDatabaseUpgradeStage
{
    Ownership,
    Backup,
    Migration,
    Validation,
}
