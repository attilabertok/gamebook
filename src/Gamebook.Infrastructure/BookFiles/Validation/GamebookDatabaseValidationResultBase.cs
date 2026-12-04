using Gamebook.Infrastructure.BookFiles.Upgrades;
using Gamebook.Infrastructure.BookFiles.Validation.Errors;

namespace Gamebook.Infrastructure.BookFiles.Validation;

public abstract record GamebookDatabaseValidationResultBase
{
    private GamebookDatabaseValidationResultBase()
    {
    }

    public void ThrowIfCancellationRequested(CancellationToken cancellationToken = default)
    {
        if (!cancellationToken.IsCancellationRequested)
        {
            return;
        }

        var cause = new OperationCanceledException(cancellationToken);
        throw this switch
        {
            Valid { BackupPath: { } backup } valid =>
                new GamebookDatabaseUpgradeCanceledException(valid.DatabasePath, backup, GamebookDatabaseUpgradeStage.Validation, cause),
            Invalid { Error: GamebookDatabaseUpgradeFailed { BackupPath: { } backup } failure } =>
                new GamebookDatabaseUpgradeCanceledException(failure.DatabasePath, backup, failure.Stage, cause),
            _ => cause,
        };
    }

    public sealed record Valid(string DatabasePath) : GamebookDatabaseValidationResultBase
    {
        public string? BackupPath { get; init; }
    }

    public sealed record Invalid(GamebookDatabaseValidationErrorBase Error) : GamebookDatabaseValidationResultBase;

    public sealed record AlreadyOpen : GamebookDatabaseValidationResultBase;
}
