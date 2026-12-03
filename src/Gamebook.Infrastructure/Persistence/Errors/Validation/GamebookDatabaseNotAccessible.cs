namespace Gamebook.Infrastructure.Persistence.Errors.Validation;

public sealed record GamebookDatabaseNotAccessible(string DatabasePath)
    : GamebookDatabaseValidationError("The selected database cannot be opened for reading and writing.");
