using Avalonia.Controls;
using Avalonia.Threading;

namespace Gamebook.UI.Dialogs;

public sealed class DialogHost : IDialogHost
{
    public Task<TResult> ShowAsync<TResult>(Window dialog, Window owner, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(dialog);
        ArgumentNullException.ThrowIfNull(owner);
        ct.ThrowIfCancellationRequested();
        dialog.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        return ModalDialogOperation.AwaitResultAsync(
            dialog.ShowDialog<TResult>(owner),
            () => Dispatcher.UIThread.Post(() => dialog.Close(default(TResult))),
            ct);
    }

    public async Task ShowMessageAsync(Window dialog, Window? owner, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(dialog);
        if (HasVisibleOwner(owner))
        {
            _ = await ShowAsync<object?>(dialog, owner!, ct);
            return;
        }

        await ShowModelessAsync(dialog, ct);
    }

    public async Task<ConfirmationResult> ShowConfirmationAsync(ConfirmationDialog dialog, Window? owner, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(dialog);
        if (HasVisibleOwner(owner))
        {
            return await ShowAsync<ConfirmationResult>(dialog, owner!, ct);
        }

        await ShowModelessAsync(dialog, ct);
        return dialog.Result;
    }

    private static bool HasVisibleOwner(Window? owner) => owner is { IsVisible: true };

    private static async Task ShowModelessAsync(Window dialog, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        dialog.Closed += OnClosed;
        try
        {
            dialog.Show();
            await ModalDialogOperation.AwaitResultAsync(
                AwaitClosureAsync(),
                () => Dispatcher.UIThread.Post(dialog.Close),
                ct);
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
