using System.Collections.Immutable;
using Gamebook.Infrastructure.BookFiles.Validation.Errors;

namespace Gamebook.Infrastructure.BookFiles.Validation;

public abstract record GamebookDatabaseClassification
{
    private GamebookDatabaseClassification()
    {
    }

    public sealed record Current(string DatabasePath) : GamebookDatabaseClassification;

    public sealed record Upgradeable(
        string DatabasePath,
        ImmutableArray<string> AppliedMigrationIds,
        ImmutableArray<string> PendingMigrationIds) : GamebookDatabaseClassification;

    public sealed record Invalid(GamebookDatabaseValidationError Error) : GamebookDatabaseClassification;
}
