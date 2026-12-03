using Gamebook.Domain.Entries;

namespace Gamebook.Editor.ViewModels;

public abstract record EditorNavigationIntent
{
    public sealed record EditEntry(EntryId Target) : EditorNavigationIntent;

    public sealed record OpenCharacter(string Name) : EditorNavigationIntent;
}
