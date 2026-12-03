using Gamebook.Editor.Drafts;

namespace Gamebook.Editor.BookSelection;

public sealed class EditorBookSwitch(
    DraftState draftState,
    Func<CancellationToken, Task<bool>> confirmDiscardChangesAsync,
    Func<string, CancellationToken, Task> activateDatabaseAsync,
    string? activeDatabasePath = null)
{
    internal DraftState DraftState { get; } = draftState;

    internal Func<CancellationToken, Task<bool>> ConfirmDiscardChangesAsync { get; } =
        confirmDiscardChangesAsync ?? throw new ArgumentNullException(nameof(confirmDiscardChangesAsync));

    internal Func<string, CancellationToken, Task> ActivateDatabaseAsync { get; } =
        activateDatabaseAsync ?? throw new ArgumentNullException(nameof(activateDatabaseAsync));

    internal string? ActiveDatabasePath { get; } = activeDatabasePath;
}
