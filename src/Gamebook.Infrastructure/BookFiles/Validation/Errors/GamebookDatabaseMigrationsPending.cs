namespace Gamebook.Infrastructure.BookFiles.Validation.Errors;

public sealed record GamebookDatabaseMigrationsPending(IReadOnlyList<string> MigrationIds)
    : GamebookDatabaseValidationError("The selected database requires migrations before it can be opened.");
