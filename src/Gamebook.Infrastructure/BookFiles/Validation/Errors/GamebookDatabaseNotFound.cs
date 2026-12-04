namespace Gamebook.Infrastructure.BookFiles.Validation.Errors;

public sealed record GamebookDatabaseNotFound(string DatabasePath)
    : GamebookDatabaseValidationErrorBase("The selected database file no longer exists.");
