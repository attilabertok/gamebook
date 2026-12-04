namespace Gamebook.Infrastructure.BookFiles.Creation;

public sealed record GamebookDatabaseCreationFailed(string DatabasePath)
    : GamebookDatabaseCreationErrorBase("The new database could not be created.");
