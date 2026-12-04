namespace Gamebook.Infrastructure.BookFiles.Validation.Errors;

public sealed record GamebookDatabaseIdentityUnavailable(string DatabasePath, string ActivePath)
    : GamebookDatabaseValidationErrorBase("Could not verify that the selected database differs from the active book. Check that both files are available, then try again.");
