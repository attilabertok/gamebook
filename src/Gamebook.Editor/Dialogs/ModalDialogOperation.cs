using SharedModalDialogOperation = Gamebook.UI.Dialogs.ModalDialogOperation;

namespace Gamebook.Editor.Dialogs;

internal static class ModalDialogOperation
{
    public static Task<TResult> AwaitResultAsync<TResult>(
        Task<TResult> dialogTask,
        Action requestClose,
        CancellationToken cancellationToken = default) =>
        SharedModalDialogOperation.AwaitResultAsync(dialogTask, requestClose, cancellationToken);
}
