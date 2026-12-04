namespace Gamebook.Infrastructure.BookFiles.Validation.Errors;

public sealed record ReaderDatabaseStartIsNotConfigured()
    : GamebookDatabaseValidationErrorBase("The selected database does not have a configured start entry.");
