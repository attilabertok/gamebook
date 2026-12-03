using Avalonia.Controls;

namespace Gamebook.Editor.Drafts;

public record EditorDraftContext(Func<CancellationToken, Task<bool>> SaveAsync, Window? Owner);
