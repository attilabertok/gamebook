using Avalonia.Controls;
using Gamebook.Editor.Dialogs;

namespace Gamebook.Editor.Drafts;

internal sealed class EditorDraftConfirmationService : IEditorDraftConfirmationService
{
    private readonly IDialogService dialogs;

    public EditorDraftConfirmationService(IDialogService? dialogs = null)
    {
        this.dialogs = dialogs ?? new DialogService();
    }

    public Task<UnsavedChangesDecision> ConfirmUnsavedChangesAsync(Window? owner, CancellationToken cancellationToken = default) =>
        ConfirmUnsavedChangesAsync(owner, "Current entry", cancellationToken);

    public Task<UnsavedChangesDecision> ConfirmUnsavedChangesAsync(Window? owner, string entryDescription, CancellationToken cancellationToken = default) =>
        dialogs.ConfirmUnsavedChangesAsync(owner, entryDescription, cancellationToken);

    public Task<bool> ConfirmDiscardDraftAsync(Window? owner, CancellationToken cancellationToken = default) =>
        dialogs.ConfirmDiscardDraftAsync(owner, cancellationToken);
}
