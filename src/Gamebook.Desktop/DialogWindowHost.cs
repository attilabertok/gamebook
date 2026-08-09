using Avalonia.Controls;

namespace Gamebook.Desktop;

internal static class DialogWindowHost
{
    public static async Task<TResult> ShowDialogAsync<TResult>(Window dialog, Window owner, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(dialog);
        ArgumentNullException.ThrowIfNull(owner);

        using var registration = ct.Register(() => dialog.Close(default(TResult)));
        return await dialog.ShowDialog<TResult>(owner).WaitAsync(ct);
    }

    public static async Task ShowMessageAsync(Window dialog, Window? owner, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(dialog);

        using var registration = ct.Register(dialog.Close);

        if (owner is not null && owner.IsVisible)
        {
            dialog.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            await dialog.ShowDialog(owner);
            return;
        }

        dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        void OnClosed(object? sender, EventArgs args)
        {
            dialog.Closed -= OnClosed;
            closed.TrySetResult();
        }

        dialog.Closed += OnClosed;
        dialog.Show();
        await closed.Task.WaitAsync(ct);
    }

    public static async Task<bool> ShowConfirmationAsync(
        Window dialog,
        Window? owner,
        Func<bool> getResult,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(dialog);
        ArgumentNullException.ThrowIfNull(getResult);

        using var registration = ct.Register(dialog.Close);

        if (owner is not null && owner.IsVisible)
        {
            dialog.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            return await dialog.ShowDialog<bool>(owner);
        }

        dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        void OnClosed(object? sender, EventArgs args)
        {
            dialog.Closed -= OnClosed;
            closed.TrySetResult();
        }

        dialog.Closed += OnClosed;
        dialog.Show();
        await closed.Task.WaitAsync(ct);
        return getResult();
    }
}
