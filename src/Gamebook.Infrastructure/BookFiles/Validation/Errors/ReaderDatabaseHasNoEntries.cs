namespace Gamebook.Infrastructure.BookFiles.Validation.Errors;

public sealed record ReaderDatabaseHasNoEntries()
    : GamebookDatabaseValidationError("The selected database has no entries and cannot be opened by Reader.");
