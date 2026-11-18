namespace Gamebook.Editor.ViewModels;

public sealed record EntryFilterOption(EntryFilter Kind, string Label)
{
    public static EntryFilterOption All { get; } = new(EntryFilter.All, "All entries");
}
