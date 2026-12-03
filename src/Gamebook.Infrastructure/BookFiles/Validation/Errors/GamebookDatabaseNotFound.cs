namespace Gamebook.Infrastructure.BookFiles.Validation.Errors;

public sealed record GamebookDatabaseNotFound(string DatabasePath)
    : GamebookDatabaseValidationError("The selected database file no longer exists.");
