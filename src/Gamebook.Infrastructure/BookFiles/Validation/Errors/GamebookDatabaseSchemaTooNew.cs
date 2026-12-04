namespace Gamebook.Infrastructure.BookFiles.Validation.Errors;

public sealed record GamebookDatabaseSchemaTooNew(IReadOnlyList<string> MigrationIds)
    : GamebookDatabaseValidationErrorBase("The selected database was created by a newer version of Gamebook.");
