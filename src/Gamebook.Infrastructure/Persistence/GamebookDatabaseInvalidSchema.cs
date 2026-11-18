namespace Gamebook.Infrastructure.Persistence;

public sealed record GamebookDatabaseInvalidSchema(string DatabasePath)
    : GamebookDatabaseValidationError("The selected database does not have a valid Gamebook schema.");
