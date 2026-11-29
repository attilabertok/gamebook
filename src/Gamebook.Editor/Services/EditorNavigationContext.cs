using Avalonia.Controls;
using Gamebook.Domain.Ids;

namespace Gamebook.Editor.Services;

public sealed record EditorNavigationContext(
    Func<EntryId, CancellationToken, Task<bool>> LoadEntryAsync,
    Func<CancellationToken, Task<bool>> SaveAsync,
    Window? Owner) : EditorDraftContext(SaveAsync, Owner);
