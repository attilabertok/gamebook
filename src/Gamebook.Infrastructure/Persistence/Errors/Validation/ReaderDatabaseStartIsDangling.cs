namespace Gamebook.Infrastructure.Persistence.Errors.Validation;

public sealed record ReaderDatabaseStartIsDangling()
    : GamebookDatabaseValidationError("The selected database's configured start entry does not exist.");
