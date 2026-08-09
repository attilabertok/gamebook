using Gamebook.Desktop;

namespace Gamebook.Desktop.Tests;

public sealed class DialogWindowHostTests
{
    [Fact]
    public async Task ConfirmationDialogAwaiter_returns_false_for_user_cancel()
    {
        var dialogCompletion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var closeRequests = 0;

        var confirmation = InvokeConfirmationAwaiter(
            dialogCompletion.Task,
            () => closeRequests++,
            TestContext.Current.CancellationToken);

        dialogCompletion.SetResult(false);

        Assert.False(await confirmation);
        Assert.Equal(0, closeRequests);
    }

    [Fact]
    public async Task ConfirmationDialogAwaiter_returns_false_when_dialog_completes_before_shutdown_cancellation()
    {
        var dialogCompletion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var shutdown = new CancellationTokenSource();
        var closeRequests = 0;

        var confirmation = InvokeConfirmationAwaiter(
            dialogCompletion.Task,
            () => closeRequests++,
            shutdown.Token);

        dialogCompletion.SetResult(false);
        shutdown.Cancel();

        Assert.False(await confirmation);
    }

    [Fact]
    public async Task ConfirmationDialogAwaiter_throws_for_shutdown_cancellation()
    {
        var dialogCompletion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var shutdown = new CancellationTokenSource();
        var closeRequests = 0;

        var confirmation = InvokeConfirmationAwaiter(
            dialogCompletion.Task,
            () => closeRequests++,
            shutdown.Token);

        shutdown.Cancel();
        dialogCompletion.SetResult(false);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => confirmation);
        Assert.Equal(1, closeRequests);
    }

    [Fact]
    public async Task ConfirmationDialogAwaiter_throws_when_shutdown_cancellation_closes_dialog_synchronously()
    {
        var dialogCompletion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var shutdown = new CancellationTokenSource();
        var closeRequests = 0;

        var confirmation = InvokeConfirmationAwaiter(
            dialogCompletion.Task,
            () =>
            {
                closeRequests++;
                dialogCompletion.SetResult(false);
            },
            shutdown.Token);

        shutdown.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => confirmation);
        Assert.Equal(1, closeRequests);
    }

    private static Task<bool> InvokeConfirmationAwaiter(
        Task<bool> dialogTask,
        Action requestClose,
        CancellationToken cancellationToken) =>
        DialogWindowHost.AwaitDialogResultAsync(dialogTask, requestClose, cancellationToken);
}
