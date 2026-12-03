namespace Gamebook.Desktop.StartingEntry;

internal static class EntryPickerSearch
{
    public static ImmutableArray<EntryPickerOption> Filter(ImmutableArray<EntryPickerOption> options, string query) =>
        string.IsNullOrWhiteSpace(query)
            ? options
            : [.. options.Where(option => option.DisplayText.Contains(query.Trim(), StringComparison.OrdinalIgnoreCase))];
}
