namespace Gamebook.Infrastructure.BookFiles.Validation.Errors;

public sealed record ReaderDatabaseStartIsNotConfigured()
    : GamebookDatabaseValidationError("The selected database does not have a configured start entry.");
