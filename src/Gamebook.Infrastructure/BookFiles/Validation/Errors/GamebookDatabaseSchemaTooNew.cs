namespace Gamebook.Infrastructure.BookFiles.Validation.Errors;

public sealed record GamebookDatabaseSchemaTooNew(IReadOnlyList<string> MigrationIds)
    : GamebookDatabaseValidationError("The selected database was created by a newer version of Gamebook.");
