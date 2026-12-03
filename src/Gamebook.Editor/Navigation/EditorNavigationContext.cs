using Avalonia.Controls;
using Gamebook.Domain.Entries;
using Gamebook.Editor.Drafts;

namespace Gamebook.Editor.Navigation;

public sealed record EditorNavigationContext(
    Func<EntryId, CancellationToken, Task<bool>> LoadEntryAsync,
    Func<CancellationToken, Task<bool>> SaveAsync,
    Window? Owner) : EditorDraftContext(SaveAsync, Owner);
