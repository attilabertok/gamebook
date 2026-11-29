namespace Gamebook.Infrastructure.Persistence;

internal sealed record GamebookDatabaseSelection(string Path, GamebookDatabaseConsumer Consumer, string? ActivePath = null)
{
    public GamebookSelectionPaths? ConflictPaths => ActivePath is null ? null : new(Path, ActivePath);
}
