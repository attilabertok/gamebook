namespace Gamebook.Infrastructure.BookFiles.Creation;

public abstract record GamebookDatabaseCreationResultBase
{
    private GamebookDatabaseCreationResultBase()
    {
    }

    public sealed record Created(string DatabasePath) : GamebookDatabaseCreationResultBase;

    public sealed record Failed(GamebookDatabaseCreationErrorBase Error) : GamebookDatabaseCreationResultBase;
}
