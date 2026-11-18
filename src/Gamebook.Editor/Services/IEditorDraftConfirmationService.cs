using Avalonia.Controls;

namespace Gamebook.Editor.Services;

public interface IEditorDraftConfirmationService
{
    Task<UnsavedChangesDecision> ConfirmUnsavedChangesAsync(
        Window? owner,
        string entryDescription,
        CancellationToken ct) => ConfirmUnsavedChangesAsync(owner, ct);

    Task<bool> ConfirmDiscardDraftAsync(Window? owner, CancellationToken ct);

    async Task<UnsavedChangesDecision> ConfirmUnsavedChangesAsync(
        Window? owner,
        CancellationToken ct)
    {
        var discard = await ConfirmDiscardDraftAsync(owner, ct);
        return discard ? UnsavedChangesDecision.Discard : UnsavedChangesDecision.Cancel;
    }
}
