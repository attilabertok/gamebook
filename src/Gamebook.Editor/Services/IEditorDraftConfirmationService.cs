using Avalonia.Controls;

namespace Gamebook.Editor.Services;

public interface IEditorDraftConfirmationService
{
    Task<UnsavedChangesDecision> ConfirmUnsavedChangesAsync(
        Window? owner,
        string entryDescription,
        CancellationToken cancellationToken = default) => ConfirmUnsavedChangesAsync(owner, cancellationToken);

    Task<bool> ConfirmDiscardDraftAsync(Window? owner, CancellationToken cancellationToken = default);

    async Task<UnsavedChangesDecision> ConfirmUnsavedChangesAsync(
        Window? owner,
        CancellationToken cancellationToken = default)
    {
        var discard = await ConfirmDiscardDraftAsync(owner, cancellationToken);
        return discard ? UnsavedChangesDecision.Discard : UnsavedChangesDecision.Cancel;
    }
}
