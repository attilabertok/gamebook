using Avalonia.Controls;
using Gamebook.Editor.ViewModels;
using Gamebook.Domain;

namespace Gamebook.Editor.Services;

public sealed class EditorNavigationService(
    EntryEditorViewModel entryEditor,
    IEditorDraftConfirmationService draftConfirmationService)
{
    private readonly EntryEditorViewModel entryEditor =
        entryEditor ?? throw new ArgumentNullException(nameof(entryEditor));
    private readonly IEditorDraftConfirmationService draftConfirmationService =
        draftConfirmationService ?? throw new ArgumentNullException(nameof(draftConfirmationService));
    private readonly List<EntryId> history = [];
    private int historyIndex = -1;

    public bool CanGoBack => historyIndex > 0;

    public bool CanGoForward => historyIndex >= 0 && historyIndex < history.Count - 1;

    public async Task<bool> NavigateToAsync(
        EntryId id,
        Func<EntryId, CancellationToken, Task<bool>> loadEntryAsync,
        Func<CancellationToken, Task<bool>> saveAsync,
        Window? owner,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(loadEntryAsync);

        if (entryEditor.CurrentEntryId == id)
        {
            return true;
        }

        var navigated = await ExecuteAfterDirtyDecisionAsync(
            () => loadEntryAsync(id, ct),
            saveAsync,
            owner,
            ct);

        if (navigated)
        {
            RecordNavigation(id);
        }

        return navigated;
    }

    public async Task<bool> CreateNewEntryAsync(
        Func<CancellationToken, Task<bool>> createNewEntryAsync,
        Func<CancellationToken, Task<bool>> saveAsync,
        Window? owner,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(createNewEntryAsync);

        return await ExecuteAfterDirtyDecisionAsync(
            () => createNewEntryAsync(ct),
            saveAsync,
            owner,
            ct);
    }

    public Task<bool> ReloadAsync(
        Func<CancellationToken, Task<bool>> reloadAsync,
        Func<CancellationToken, Task<bool>> saveAsync,
        Window? owner,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(reloadAsync);

        return ExecuteAfterDirtyDecisionAsync(
            () => reloadAsync(ct),
            saveAsync,
            owner,
            ct);
    }

    public Task<bool> CanCloseAsync(
        Func<CancellationToken, Task<bool>> saveAsync,
        Window? owner,
        CancellationToken ct) =>
        ExecuteAfterDirtyDecisionAsync(
            static () => Task.FromResult(true),
            saveAsync,
            owner,
            ct);

    public Task<bool> GoBackAsync(
        Func<EntryId, CancellationToken, Task<bool>> loadEntryAsync,
        Func<CancellationToken, Task<bool>> saveAsync,
        Window? owner,
        CancellationToken ct) =>
        NavigateHistoryAsync(historyIndex - 1, loadEntryAsync, saveAsync, owner, ct);

    public Task<bool> GoForwardAsync(
        Func<EntryId, CancellationToken, Task<bool>> loadEntryAsync,
        Func<CancellationToken, Task<bool>> saveAsync,
        Window? owner,
        CancellationToken ct) =>
        NavigateHistoryAsync(historyIndex + 1, loadEntryAsync, saveAsync, owner, ct);

    private async Task<bool> NavigateHistoryAsync(
        int targetIndex,
        Func<EntryId, CancellationToken, Task<bool>> loadEntryAsync,
        Func<CancellationToken, Task<bool>> saveAsync,
        Window? owner,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(loadEntryAsync);

        if (targetIndex < 0 || targetIndex >= history.Count)
        {
            return false;
        }

        var navigated = await ExecuteAfterDirtyDecisionAsync(
            () => loadEntryAsync(history[targetIndex], ct),
            saveAsync,
            owner,
            ct);

        if (navigated)
        {
            historyIndex = targetIndex;
        }

        return navigated;
    }

    private async Task<bool> ExecuteAfterDirtyDecisionAsync(
        Func<Task<bool>> actionAsync,
        Func<CancellationToken, Task<bool>> saveAsync,
        Window? owner,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(actionAsync);
        ArgumentNullException.ThrowIfNull(saveAsync);
        ct.ThrowIfCancellationRequested();

        using var editingLock = entryEditor.DisableEditing();

        if (!entryEditor.IsDirty)
        {
            return await actionAsync();
        }

        var decision = await draftConfirmationService.ConfirmUnsavedChangesAsync(owner, ct);
        return decision switch
        {
            UnsavedChangesDecision.Save when await saveAsync(ct) => await actionAsync(),
            UnsavedChangesDecision.Discard => await actionAsync(),
            _ => false
        };
    }

    private void RecordNavigation(EntryId id)
    {
        if (CanGoForward)
        {
            history.RemoveRange(historyIndex + 1, history.Count - historyIndex - 1);
        }

        history.Add(id);
        historyIndex = history.Count - 1;
    }
}
