namespace Gamebook.Infrastructure.Persistence;

public sealed record GamebookDatabaseCreationFailed(string DatabasePath)
    : GamebookDatabaseCreationError("The new database could not be created.");
