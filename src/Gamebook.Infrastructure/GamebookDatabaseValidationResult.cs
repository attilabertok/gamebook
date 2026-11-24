namespace Gamebook.Infrastructure.Persistence;

public abstract record GamebookDatabaseValidationResult
{
    private GamebookDatabaseValidationResult()
    {
    }

    public void ThrowIfCancellationRequested(CancellationToken ct)
    {
        if (!ct.IsCancellationRequested)
        {
            return;
        }

        var cause = new OperationCanceledException(ct);
        throw this switch
        {
            Valid { BackupPath: { } backup } valid =>
                new GamebookDatabaseUpgradeCanceledException(valid.DatabasePath, backup, GamebookDatabaseUpgradeStage.Validation, cause),
            Invalid { Error: GamebookDatabaseUpgradeFailed { BackupPath: { } backup } failure } =>
                new GamebookDatabaseUpgradeCanceledException(failure.DatabasePath, backup, failure.Stage, cause),
            _ => cause,
        };
    }

    public sealed record Valid(string DatabasePath) : GamebookDatabaseValidationResult
    {
        public string? BackupPath { get; init; }
    }

    public sealed record Invalid(GamebookDatabaseValidationError Error) : GamebookDatabaseValidationResult;

    public sealed record AlreadyOpen : GamebookDatabaseValidationResult;
}
