namespace Gamebook.Infrastructure.Persistence.Errors.Validation;

public sealed record GamebookDatabaseNotSqlite(string DatabasePath)
    : GamebookDatabaseValidationError("The selected file is not a SQLite database.");
