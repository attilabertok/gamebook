namespace Gamebook.Infrastructure.BookFiles.Validation.Errors;

public sealed record GamebookDatabaseInvalidSchema(string DatabasePath)
    : GamebookDatabaseValidationErrorBase("The selected database does not have a valid Gamebook schema.");
