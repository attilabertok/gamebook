namespace Gamebook.Infrastructure.BookFiles.Creation;

public sealed record GamebookDatabaseAlreadyExists(string DatabasePath)
    : GamebookDatabaseCreationErrorBase("A database already exists at the selected path. Choose another name.");
