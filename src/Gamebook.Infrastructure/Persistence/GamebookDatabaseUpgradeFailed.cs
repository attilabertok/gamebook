using Gamebook.Infrastructure.Persistence.Errors.Validation;

namespace Gamebook.Infrastructure.Persistence;

public sealed record GamebookDatabaseUpgradeFailed(
    string DatabasePath,
    string? BackupPath,
    GamebookDatabaseUpgradeStage Stage,
    string Reason) : GamebookDatabaseValidationError(Reason);
