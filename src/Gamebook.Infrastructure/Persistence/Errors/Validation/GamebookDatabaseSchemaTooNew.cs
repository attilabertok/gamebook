namespace Gamebook.Infrastructure.Persistence.Errors.Validation;

public sealed record GamebookDatabaseSchemaTooNew(IReadOnlyList<string> MigrationIds)
    : GamebookDatabaseValidationError("The selected database was created by a newer version of Gamebook.");
