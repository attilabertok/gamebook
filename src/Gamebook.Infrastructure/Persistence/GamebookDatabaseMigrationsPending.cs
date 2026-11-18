namespace Gamebook.Infrastructure.Persistence;

public sealed record GamebookDatabaseMigrationsPending(IReadOnlyList<string> MigrationIds)
    : GamebookDatabaseValidationError("The selected database requires migrations before it can be opened.");
