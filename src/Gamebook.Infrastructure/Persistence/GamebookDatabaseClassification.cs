using System.Collections.Immutable;
using Gamebook.Infrastructure.Persistence.Errors.Validation;

namespace Gamebook.Infrastructure.Persistence;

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
