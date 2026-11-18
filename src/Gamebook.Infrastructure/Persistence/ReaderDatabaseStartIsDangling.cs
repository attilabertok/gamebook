namespace Gamebook.Infrastructure.Persistence;

public sealed record ReaderDatabaseStartIsDangling()
    : GamebookDatabaseValidationError("The selected database's configured start entry does not exist.");
