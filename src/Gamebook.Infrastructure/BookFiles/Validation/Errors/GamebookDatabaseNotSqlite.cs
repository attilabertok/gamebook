namespace Gamebook.Infrastructure.BookFiles.Validation.Errors;

public sealed record GamebookDatabaseNotSqlite(string DatabasePath)
    : GamebookDatabaseValidationError("The selected file is not a SQLite database.");
