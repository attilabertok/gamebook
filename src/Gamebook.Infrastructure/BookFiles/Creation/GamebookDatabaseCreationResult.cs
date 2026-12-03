namespace Gamebook.Infrastructure.BookFiles.Creation;

public abstract record GamebookDatabaseCreationResult
{
    private GamebookDatabaseCreationResult()
    {
    }

    public sealed record Created(string DatabasePath) : GamebookDatabaseCreationResult;

    public sealed record Failed(GamebookDatabaseCreationError Error) : GamebookDatabaseCreationResult;
}
