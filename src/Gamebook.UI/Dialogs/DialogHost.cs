using Avalonia.Controls;
using Avalonia.Threading;

namespace Gamebook.UI.Dialogs;

public sealed class DialogHost : IDialogHost
{
    public Task<TResult> ShowAsync<TResult>(Window dialog, Window owner, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dialog);
        ArgumentNullException.ThrowIfNull(owner);
        cancellationToken.ThrowIfCancellationRequested();
        dialog.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        return ModalDialogOperation.AwaitResultAsync(
            dialog.ShowDialog<TResult>(owner),
            () => Dispatcher.UIThread.Post(() => dialog.Close(default(TResult))),
            cancellationToken);
    }

    public async Task ShowMessageAsync(Window dialog, Window? owner, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dialog);
        if (HasVisibleOwner(owner))
        {
            _ = await ShowAsync<object?>(dialog, owner!, cancellationToken);
            return;
        }

        await ShowModelessAsync(dialog, cancellationToken);
    }

    public async Task<ConfirmationResult> ShowConfirmationAsync(ConfirmationDialog dialog, Window? owner, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dialog);
        if (HasVisibleOwner(owner))
        {
            return await ShowAsync<ConfirmationResult>(dialog, owner!, cancellationToken);
        }

        await ShowModelessAsync(dialog, cancellationToken);
        return dialog.Result;
    }

    private static bool HasVisibleOwner(Window? owner) => owner is { IsVisible: true };

    private static async Task ShowModelessAsync(Window dialog, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        dialog.Closed += OnClosed;
        try
        {
            dialog.Show();
            await ModalDialogOperation.AwaitResultAsync(
                AwaitClosureAsync(),
                () => Dispatcher.UIThread.Post(dialog.Close),
                cancellationToken);
        }
        finally
        {
            dialog.Closed -= OnClosed;
        }

        void OnClosed(object? sender, EventArgs args) => closed.TrySetResult();

        async Task<object?> AwaitClosureAsync()
        {
            await closed.Task;
            return null;
        }
    }
}
