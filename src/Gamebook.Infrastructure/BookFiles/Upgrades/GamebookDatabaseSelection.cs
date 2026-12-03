using Gamebook.Infrastructure.BookFiles.Validation;

namespace Gamebook.Infrastructure.BookFiles.Upgrades;

internal sealed record GamebookDatabaseSelection(string Path, GamebookDatabaseConsumer Consumer, string? ActivePath = null)
{
    public GamebookSelectionPaths? ConflictPaths => ActivePath is null ? null : new(Path, ActivePath);
}
