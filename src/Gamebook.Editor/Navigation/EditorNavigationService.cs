using System.ComponentModel;
using Gamebook.Domain.Entries;
using Gamebook.Domain.Foundation;
using Gamebook.Editor.Drafts;
using Gamebook.Editor.Entries;

namespace Gamebook.Editor.Navigation;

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
        EditorNavigationContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(context.LoadEntryAsync);

        if (entryEditor.CurrentEntryId == id)
        {
            return true;
        }

        var source = Option<EntryId>.None();
        Task<bool> LoadTargetAsync()
        {
            source = entryEditor.CurrentEntryId is { } current ? Option<EntryId>.Some(current) : Option<EntryId>.None();
            return context.LoadEntryAsync(id, cancellationToken);
        }

        var navigated = await ExecuteAfterDirtyDecisionAsync(
            LoadTargetAsync,
            context,
            cancellationToken);

        if (navigated)
        {
            RecordNavigation(source, id);
        }

        return navigated;
    }

    public async Task<bool> CreateNewEntryAsync(
        Func<CancellationToken, Task<bool>> createNewEntryAsync,
        EditorDraftContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(createNewEntryAsync);

        return await ExecuteAfterDirtyDecisionAsync(
            () => createNewEntryAsync(cancellationToken),
            context,
            cancellationToken);
    }

    public Task<bool> ReloadAsync(
        Func<CancellationToken, Task<bool>> reloadAsync,
        EditorDraftContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(reloadAsync);

        return ExecuteAfterDirtyDecisionAsync(
            () => reloadAsync(cancellationToken),
            context,
            cancellationToken);
    }

    public Task<bool> CanCloseAsync(
        EditorDraftContext context,
        CancellationToken cancellationToken = default) =>
        ExecuteAfterDirtyDecisionAsync(
            static () => Task.FromResult(true),
            context,
            cancellationToken);

    public Task<bool> GoBackAsync(
        EditorNavigationContext context,
        CancellationToken cancellationToken = default) =>
        NavigateHistoryAsync(history.Position - 1, context, cancellationToken);

    public Task<bool> GoForwardAsync(
        EditorNavigationContext context,
        CancellationToken cancellationToken = default) =>
        NavigateHistoryAsync(history.Position + 1, context, cancellationToken);

    private async Task<bool> NavigateHistoryAsync(
        int targetIndex,
        EditorNavigationContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(context.LoadEntryAsync);

        if (targetIndex < 0 || targetIndex >= history.Entries.Length)
        {
            return false;
        }

        var navigated = await ExecuteAfterDirtyDecisionAsync(
            () => context.LoadEntryAsync(history.Entries[targetIndex], cancellationToken),
            context,
            cancellationToken);

        if (navigated)
        {
            SetHistory(history.At(targetIndex));
        }

        return navigated;
    }

    private async Task<bool> ExecuteAfterDirtyDecisionAsync(
        Func<Task<bool>> actionAsync,
        EditorDraftContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(actionAsync);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(context.SaveAsync);
        cancellationToken.ThrowIfCancellationRequested();

        using var editingLock = entryEditor.DisableEditing();

        if (!entryEditor.IsDirty)
        {
            return await actionAsync();
        }

        var description = entryEditor.CurrentEntryId is { } id ? id.Format() : "New entry";
        var decision = await draftConfirmationService.ConfirmUnsavedChangesAsync(context.Owner, description, cancellationToken);
        return decision switch
        {
            UnsavedChangesDecision.Save when await context.SaveAsync(cancellationToken) => await actionAsync(),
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
