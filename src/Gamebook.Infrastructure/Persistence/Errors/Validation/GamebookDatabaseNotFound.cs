namespace Gamebook.Infrastructure.Persistence.Errors.Validation;

public sealed record GamebookDatabaseNotFound(string DatabasePath)
    : GamebookDatabaseValidationError("The selected database file no longer exists.");
