using Gamebook.UI.Dialogs;
using SharedModalDialogOperation = Gamebook.UI.ModalDialogOperation;

namespace Gamebook.Desktop;

internal static class DialogWindowHost
{
    public static Task<TResult> ShowDialogAsync<TResult>(Window dialog, Window owner, CancellationToken ct) =>
        new DialogHost().ShowAsync<TResult>(dialog, owner, ct);

    internal static Task<TResult> AwaitDialogResultAsync<TResult>(
        Task<TResult> dialogTask,
        Action requestClose,
        CancellationToken ct) =>
        SharedModalDialogOperation.AwaitResultAsync(dialogTask, requestClose, ct);
}
