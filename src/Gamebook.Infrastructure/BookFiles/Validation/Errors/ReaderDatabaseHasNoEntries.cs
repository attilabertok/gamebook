namespace Gamebook.Infrastructure.BookFiles.Validation.Errors;

public sealed record ReaderDatabaseHasNoEntries()
    : GamebookDatabaseValidationErrorBase("The selected database has no entries and cannot be opened by Reader.");
