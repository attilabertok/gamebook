namespace Gamebook.Infrastructure.BookFiles.Validation.Errors;

public sealed record GamebookDatabaseNotAccessible(string DatabasePath)
    : GamebookDatabaseValidationErrorBase("The selected database cannot be opened for reading and writing.");
