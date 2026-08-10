using SharedModalDialogOperation = Gamebook.Desktop.Shared.ModalDialogOperation;

namespace Gamebook.Editor;

internal static class ModalDialogOperation
{
    public static Task<TResult> AwaitResultAsync<TResult>(
        Task<TResult> dialogTask,
        Action requestClose,
        CancellationToken ct) =>
        SharedModalDialogOperation.AwaitResultAsync(dialogTask, requestClose, ct);
}
