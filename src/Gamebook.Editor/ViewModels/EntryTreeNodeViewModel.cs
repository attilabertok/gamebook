using Gamebook.Domain.Entries;

namespace Gamebook.Editor.ViewModels;

public sealed record EntryTreeNodeViewModel(
    string Label,
    IReadOnlyList<EntryTreeNodeViewModel> Children,
    EntryId? EntryId = null,
    bool IsPlaceholder = false)
{
    public EntryCreationContext CreationContext { get; init; } = EntryCreationContext.Empty;
}
