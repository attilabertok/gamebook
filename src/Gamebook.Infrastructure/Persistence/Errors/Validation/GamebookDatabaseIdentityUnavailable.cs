namespace Gamebook.Infrastructure.Persistence.Errors.Validation;

public sealed record GamebookDatabaseIdentityUnavailable(string DatabasePath, string ActivePath)
    : GamebookDatabaseValidationError("Could not verify that the selected database differs from the active book. Check that both files are available, then try again.");
