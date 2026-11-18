namespace Gamebook.Infrastructure.Persistence;

public sealed record GamebookDatabaseNotFound(string DatabasePath)
    : GamebookDatabaseValidationError("The selected database file no longer exists.");
