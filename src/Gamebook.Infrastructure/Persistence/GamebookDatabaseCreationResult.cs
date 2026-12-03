using Gamebook.Infrastructure.Persistence.Errors;
using Gamebook.Infrastructure.Persistence.Errors.Creation;

namespace Gamebook.Infrastructure.Persistence;

public abstract record GamebookDatabaseCreationResult
{
    private GamebookDatabaseCreationResult()
    {
    }

    public sealed record Created(string DatabasePath) : GamebookDatabaseCreationResult;

    public sealed record Failed(GamebookDatabaseCreationError Error) : GamebookDatabaseCreationResult;
}
