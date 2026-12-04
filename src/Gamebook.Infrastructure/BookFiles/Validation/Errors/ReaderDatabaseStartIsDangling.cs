namespace Gamebook.Infrastructure.BookFiles.Validation.Errors;

public sealed record ReaderDatabaseStartIsDangling()
    : GamebookDatabaseValidationErrorBase("The selected database's configured start entry does not exist.");
