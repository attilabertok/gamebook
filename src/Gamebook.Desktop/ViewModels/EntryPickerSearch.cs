using System.Collections.Immutable;

namespace Gamebook.Desktop.ViewModels;

internal static class EntryPickerSearch
{
    public static ImmutableArray<EntryPickerOption> Filter(ImmutableArray<EntryPickerOption> options, string query) =>
        string.IsNullOrWhiteSpace(query)
            ? options
            : [.. options.Where(option => option.DisplayText.Contains(query.Trim(), StringComparison.OrdinalIgnoreCase))];
}
