namespace Gamebook.Infrastructure.Persistence;

public sealed record GamebookDatabaseNotSqlite(string DatabasePath)
    : GamebookDatabaseValidationError("The selected file is not a SQLite database.");
