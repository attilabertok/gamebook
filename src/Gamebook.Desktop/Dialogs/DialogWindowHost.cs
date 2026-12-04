using Gamebook.UI.Dialogs;
using SharedModalDialogOperation = Gamebook.UI.Dialogs.ModalDialogOperation;

namespace Gamebook.Desktop.Dialogs;

internal static class DialogWindowHost
{
    public static Task<TResult> ShowDialogAsync<TResult>(Window dialog, Window owner, CancellationToken cancellationToken = default) =>
        new DialogHost().ShowAsync<TResult>(dialog, owner, cancellationToken);

    internal static Task<TResult> AwaitDialogResultAsync<TResult>(
        Task<TResult> dialogTask,
        Action requestClose,
        CancellationToken cancellationToken = default) =>
        SharedModalDialogOperation.AwaitResultAsync(dialogTask, requestClose, cancellationToken);
}
