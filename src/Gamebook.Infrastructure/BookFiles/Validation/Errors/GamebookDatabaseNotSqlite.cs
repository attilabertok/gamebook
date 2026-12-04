namespace Gamebook.Infrastructure.BookFiles.Validation.Errors;

public sealed record GamebookDatabaseNotSqlite(string DatabasePath)
    : GamebookDatabaseValidationErrorBase("The selected file is not a SQLite database.");
