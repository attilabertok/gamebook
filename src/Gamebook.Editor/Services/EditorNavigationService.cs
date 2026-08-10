using Avalonia.Controls;
using Gamebook.Editor.ViewModels;
using Gamebook.Domain;

namespace Gamebook.Editor.Services;

public sealed class EditorNavigationService(
    EntryEditorViewModel entryEditor,
    IEditorDraftConfirmationService draftConfirmationService)
{
    private readonly EntryEditorViewModel _entryEditor =
        entryEditor ?? throw new ArgumentNullException(nameof(entryEditor));
    private readonly IEditorDraftConfirmationService _draftConfirmationService =
        draftConfirmationService ?? throw new ArgumentNullException(nameof(draftConfirmationService));
    private readonly List<EntryId> _history = [];
    private int _historyIndex = -1;

    public bool CanGoBack => _historyIndex > 0;

    public bool CanGoForward => _historyIndex >= 0 && _historyIndex < _history.Count - 1;

    public async Task<bool> NavigateToAsync(
        EntryId id,
        Func<EntryId, CancellationToken, Task<bool>> loadEntryAsync,
        Func<CancellationToken, Task<bool>> saveAsync,
        Window? owner,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(loadEntryAsync);

        if (_entryEditor.CurrentEntryId == id)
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
        NavigateHistoryAsync(_historyIndex - 1, loadEntryAsync, saveAsync, owner, ct);

    public Task<bool> GoForwardAsync(
        Func<EntryId, CancellationToken, Task<bool>> loadEntryAsync,
        Func<CancellationToken, Task<bool>> saveAsync,
        Window? owner,
        CancellationToken ct) =>
        NavigateHistoryAsync(_historyIndex + 1, loadEntryAsync, saveAsync, owner, ct);

    private async Task<bool> NavigateHistoryAsync(
        int targetIndex,
        Func<EntryId, CancellationToken, Task<bool>> loadEntryAsync,
        Func<CancellationToken, Task<bool>> saveAsync,
        Window? owner,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(loadEntryAsync);

        if (targetIndex < 0 || targetIndex >= _history.Count)
        {
            return false;
        }

        var navigated = await ExecuteAfterDirtyDecisionAsync(
            () => loadEntryAsync(_history[targetIndex], ct),
            saveAsync,
            owner,
            ct);

        if (navigated)
        {
            _historyIndex = targetIndex;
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

        using var editingLock = _entryEditor.DisableEditing();

        if (!_entryEditor.IsDirty)
        {
            return await actionAsync();
        }

        var decision = await _draftConfirmationService.ConfirmUnsavedChangesAsync(owner, ct);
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
            _history.RemoveRange(_historyIndex + 1, _history.Count - _historyIndex - 1);
        }

        _history.Add(id);
        _historyIndex = _history.Count - 1;
    }
}
