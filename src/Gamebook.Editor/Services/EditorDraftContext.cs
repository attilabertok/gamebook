using Avalonia.Controls;

namespace Gamebook.Editor.Services;

public record EditorDraftContext(Func<CancellationToken, Task<bool>> SaveAsync, Window? Owner);
