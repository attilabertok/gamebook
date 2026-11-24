namespace Gamebook.Infrastructure.Persistence;

public abstract record GamebookDatabaseValidationResult
{
    private GamebookDatabaseValidationResult()
    {
    }

    public sealed record Valid(string DatabasePath) : GamebookDatabaseValidationResult
    {
        public string? BackupPath { get; init; }
    }

    public sealed record Invalid(GamebookDatabaseValidationError Error) : GamebookDatabaseValidationResult;
}
