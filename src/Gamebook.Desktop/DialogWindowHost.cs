using System.Threading;
using Avalonia.Threading;
using SharedModalDialogOperation = Gamebook.Desktop.Shared.ModalDialogOperation;

namespace Gamebook.Desktop;

internal static class DialogWindowHost
{
    public static async Task<TResult> ShowDialogAsync<TResult>(Window dialog, Window owner, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(dialog);
        ArgumentNullException.ThrowIfNull(owner);

        return await AwaitDialogResultAsync(
            dialog.ShowDialog<TResult>(owner),
            () => Dispatcher.UIThread.Post(() => dialog.Close(default(TResult))),
            ct);
    }

    public static async Task ShowMessageAsync(Window dialog, Window? owner, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(dialog);

        if (owner is not null && owner.IsVisible)
        {
            dialog.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            _ = await AwaitDialogResultAsync(
                dialog.ShowDialog<object?>(owner),
                () => Dispatcher.UIThread.Post(dialog.Close),
                ct);
            return;
        }

        dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        var closed = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        dialog.Closed += OnClosed;
        dialog.Show();
        _ = await AwaitDialogResultAsync(
            closed.Task,
            () => Dispatcher.UIThread.Post(dialog.Close),
            ct);
        return;

        void OnClosed(object? sender, EventArgs args)
        {
            dialog.Closed -= OnClosed;
            closed.TrySetResult(true);
        }
    }

    public static async Task<bool> ShowConfirmationAsync(
        Window dialog,
        Window? owner,
        Func<bool> getResult,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(dialog);
        ArgumentNullException.ThrowIfNull(getResult);

        if (owner is not null && owner.IsVisible)
        {
            dialog.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            return await AwaitDialogResultAsync(
                dialog.ShowDialog<bool>(owner),
                () => Dispatcher.UIThread.Post(() => dialog.Close(false)),
                ct);
        }

        dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        var closed = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        dialog.Closed += OnClosed;
        dialog.Show();
        _ = await AwaitDialogResultAsync(
            closed.Task,
            () => Dispatcher.UIThread.Post(dialog.Close),
            ct);
        return getResult();

        void OnClosed(object? sender, EventArgs args)
        {
            dialog.Closed -= OnClosed;
            closed.TrySetResult(true);
        }
    }

    internal static Task<TResult> AwaitDialogResultAsync<TResult>(
        Task<TResult> dialogTask,
        Action requestClose,
        CancellationToken ct) =>
        SharedModalDialogOperation.AwaitResultAsync(dialogTask, requestClose, ct);
}
