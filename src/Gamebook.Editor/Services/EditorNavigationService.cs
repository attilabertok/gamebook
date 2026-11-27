using System.ComponentModel;
using Avalonia.Controls;
using Gamebook.Domain.Foundation;
using Gamebook.Domain.Ids;
using Gamebook.Editor.ViewModels;

namespace Gamebook.Editor.Services;

public sealed class EditorNavigationService(
    EntryEditorViewModel entryEditor,
    IEditorDraftConfirmationService draftConfirmationService) : INotifyPropertyChanged
{
    private readonly EntryEditorViewModel entryEditor =
        entryEditor ?? throw new ArgumentNullException(nameof(entryEditor));

    private readonly IEditorDraftConfirmationService draftConfirmationService =
        draftConfirmationService ?? throw new ArgumentNullException(nameof(draftConfirmationService));

    private EditorHistory<EntryId> history = EditorHistory<EntryId>.Empty;

    public event PropertyChangedEventHandler? PropertyChanged;

    public bool CanGoBack => history.CanGoBack;

    public bool CanGoForward => history.CanGoForward;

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

        var source = Option<EntryId>.None();
        Task<bool> LoadTargetAsync()
        {
            source = entryEditor.CurrentEntryId is { } current ? Option<EntryId>.Some(current) : Option<EntryId>.None();
            return loadEntryAsync(id, ct);
        }

        var navigated = await ExecuteAfterDirtyDecisionAsync(
            LoadTargetAsync,
            saveAsync,
            owner,
            ct);

        if (navigated)
        {
            RecordNavigation(source, id);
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
        NavigateHistoryAsync(history.Position - 1, loadEntryAsync, saveAsync, owner, ct);

    public Task<bool> GoForwardAsync(
        Func<EntryId, CancellationToken, Task<bool>> loadEntryAsync,
        Func<CancellationToken, Task<bool>> saveAsync,
        Window? owner,
        CancellationToken ct) =>
        NavigateHistoryAsync(history.Position + 1, loadEntryAsync, saveAsync, owner, ct);

    private async Task<bool> NavigateHistoryAsync(
        int targetIndex,
        Func<EntryId, CancellationToken, Task<bool>> loadEntryAsync,
        Func<CancellationToken, Task<bool>> saveAsync,
        Window? owner,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(loadEntryAsync);

        if (targetIndex < 0 || targetIndex >= history.Entries.Length)
        {
            return false;
        }

        var navigated = await ExecuteAfterDirtyDecisionAsync(
            () => loadEntryAsync(history.Entries[targetIndex], ct),
            saveAsync,
            owner,
            ct);

        if (navigated)
        {
            SetHistory(history.At(targetIndex));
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

        var description = entryEditor.CurrentEntryId is { } id ? id.Format() : "New entry";
        var decision = await draftConfirmationService.ConfirmUnsavedChangesAsync(owner, description, ct);
        return decision switch
        {
            UnsavedChangesDecision.Save when await saveAsync(ct) => await actionAsync(),
            UnsavedChangesDecision.Discard => await actionAsync(),
            _ => false,
        };
    }

    private void RecordNavigation(Option<EntryId> source, EntryId target)
    {
        SetHistory(history.RecordTransition(source, target));
    }

    private void SetHistory(EditorHistory<EntryId> value)
    {
        history = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CanGoBack)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CanGoForward)));
    }
}
