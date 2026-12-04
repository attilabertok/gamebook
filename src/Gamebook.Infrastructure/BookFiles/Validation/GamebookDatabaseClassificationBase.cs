using System.Collections.Immutable;
using Gamebook.Infrastructure.BookFiles.Validation.Errors;

namespace Gamebook.Infrastructure.BookFiles.Validation;

public abstract record GamebookDatabaseClassificationBase
{
    private GamebookDatabaseClassificationBase()
    {
    }

    public sealed record Current(string DatabasePath) : GamebookDatabaseClassificationBase;

    public sealed record Upgradeable(
        string DatabasePath,
        ImmutableArray<string> AppliedMigrationIds,
        ImmutableArray<string> PendingMigrationIds) : GamebookDatabaseClassificationBase;

    public sealed record Invalid(GamebookDatabaseValidationErrorBase Error) : GamebookDatabaseClassificationBase;
}
