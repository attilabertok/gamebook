namespace Gamebook.Infrastructure.Persistence.Errors.Validation;

public sealed record GamebookDatabaseMigrationsPending(IReadOnlyList<string> MigrationIds)
    : GamebookDatabaseValidationError("The selected database requires migrations before it can be opened.");
