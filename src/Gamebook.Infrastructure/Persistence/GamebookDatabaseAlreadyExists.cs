namespace Gamebook.Infrastructure.Persistence;

public sealed record GamebookDatabaseAlreadyExists(string DatabasePath)
    : GamebookDatabaseCreationError("A database already exists at the selected path. Choose another name.");
