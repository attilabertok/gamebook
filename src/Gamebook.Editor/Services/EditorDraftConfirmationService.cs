using Avalonia.Controls;

namespace Gamebook.Editor.Services;

internal sealed class EditorDraftConfirmationService : IEditorDraftConfirmationService
{
    private readonly IDialogService dialogs;

    public EditorDraftConfirmationService(IDialogService? dialogs = null)
    {
        this.dialogs = dialogs ?? new DialogService();
    }

    public Task<UnsavedChangesDecision> ConfirmUnsavedChangesAsync(Window? owner, CancellationToken ct) =>
        ConfirmUnsavedChangesAsync(owner, "Current entry", ct);

    public Task<UnsavedChangesDecision> ConfirmUnsavedChangesAsync(Window? owner, string entryDescription, CancellationToken ct) =>
        dialogs.ConfirmUnsavedChangesAsync(owner, entryDescription, ct);

    public Task<bool> ConfirmDiscardDraftAsync(Window? owner, CancellationToken ct) =>
        dialogs.ConfirmDiscardDraftAsync(owner, ct);
}
