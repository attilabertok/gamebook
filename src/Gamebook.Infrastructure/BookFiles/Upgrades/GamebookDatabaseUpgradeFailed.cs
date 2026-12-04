using Gamebook.Infrastructure.BookFiles.Validation.Errors;

namespace Gamebook.Infrastructure.BookFiles.Upgrades;

public sealed record GamebookDatabaseUpgradeFailed(
    string DatabasePath,
    string? BackupPath,
    GamebookDatabaseUpgradeStage Stage,
    string Reason) : GamebookDatabaseValidationErrorBase(Reason);
