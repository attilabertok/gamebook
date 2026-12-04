using Gamebook.Domain.Entries;

namespace Gamebook.Editor.Navigation;

public abstract record EditorNavigationIntentBase
{
    public sealed record EditEntry(EntryId Target) : EditorNavigationIntentBase;

    public sealed record OpenCharacter(string Name) : EditorNavigationIntentBase;
}
