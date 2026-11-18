namespace Gamebook.Infrastructure.Persistence;

public sealed record ReaderDatabaseHasNoEntries()
    : GamebookDatabaseValidationError("The selected database has no entries and cannot be opened by Reader.");
