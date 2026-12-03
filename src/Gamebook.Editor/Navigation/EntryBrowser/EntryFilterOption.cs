namespace Gamebook.Editor.Navigation.EntryBrowser;

public sealed record EntryFilterOption(EntryFilter Kind, string Label)
{
    public static EntryFilterOption All { get; } = new(EntryFilter.All, "All entries");
}
