namespace Gamebook.Infrastructure.Persistence;

public sealed record ReaderDatabaseStartIsNotConfigured()
    : GamebookDatabaseValidationError("The selected database does not have a configured start entry.");
