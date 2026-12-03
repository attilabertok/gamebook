using Gamebook.Domain.Entries;
using Gamebook.Editor.Entries;

namespace Gamebook.Editor.Navigation.EntryBrowser;

public sealed record EntryTreeNodeViewModel(
    string Label,
    IReadOnlyList<EntryTreeNodeViewModel> Children,
    EntryId? EntryId = null,
    bool IsPlaceholder = false)
{
    public EntryCreationContext CreationContext { get; init; } = EntryCreationContext.Empty;
}
