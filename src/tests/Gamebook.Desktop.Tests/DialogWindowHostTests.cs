using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Gamebook.Desktop;
using Gamebook.UI;

namespace Gamebook.Desktop.Tests;

[Collection(nameof(AvaloniaTestCollection))]
public sealed class DialogWindowHostTests
{
    [Fact]
    public async Task ConfirmationDialogAwaiter_returns_the_normal_dialog_result()
    {
        var dialogCompletion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        var confirmation = InvokeConfirmationAwaiter(
            dialogCompletion.Task,
            static () => { },
            TestContext.Current.CancellationToken);

        dialogCompletion.SetResult(true);

        Assert.True(await confirmation);
    }

    [Fact]
    public async Task ConfirmationDialogAwaiter_propagates_dialog_faults()
    {
        var dialogCompletion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        var confirmation = InvokeConfirmationAwaiter(
            dialogCompletion.Task,
            static () => { },
            TestContext.Current.CancellationToken);

        dialogCompletion.SetException(new InvalidOperationException("Dialog failed."));

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => confirmation);
        Assert.Equal("Dialog failed.", exception.Message);
    }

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

    [AvaloniaFact]
    public async Task ShowConfirmationAsync_shutdown_from_a_background_thread_dispatches_dialog_close_to_the_ui_thread()
    {
        var uiThreadId = Environment.CurrentManagedThreadId;
        var owner = new Window();
        var dialog = new Window();
        int? closedThreadId = null;
        dialog.Closed += (_, _) => closedThreadId = Environment.CurrentManagedThreadId;
        using var shutdown = new CancellationTokenSource();

        try
        {
            owner.Show();
            var confirmation = DialogWindowHost.ShowConfirmationAsync(dialog, owner, static () => false, shutdown.Token);
            Dispatcher.UIThread.RunJobs();

            Assert.True(dialog.IsVisible);

            await Task.Run(shutdown.Cancel);

            Assert.True(dialog.IsVisible);

            Dispatcher.UIThread.RunJobs();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => confirmation);
            Assert.Equal(uiThreadId, closedThreadId);
        }
        finally
        {
            dialog.Close();
            owner.Close();
        }
    }

    [AvaloniaFact]
    public async Task ConfirmationDialogAwaiter_shutdown_waits_for_a_queued_close_before_releasing_the_tracked_operation()
    {
        var dialogCompletion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var closeQueued = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var closeExecuted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var lifetime = new WindowOperationLifetime();
        Task<bool>? dialogOperation = null;
        var trackedOperation = lifetime.TrackAsync(
            ct =>
            {
                dialogOperation = InvokeConfirmationAwaiter(
                    dialogCompletion.Task,
                    () =>
                    {
                        closeQueued.TrySetResult();
                        Dispatcher.UIThread.Post(
                            () =>
                            {
                                closeExecuted.TrySetResult();
                                dialogCompletion.TrySetResult(false);
                            });
                    },
                    ct);
                return dialogOperation;
            });

        var shutdown = lifetime.ShutdownAsync();

        Assert.NotNull(dialogOperation);
        Assert.True(closeQueued.Task.IsCompleted);
        Assert.False(closeExecuted.Task.IsCompleted);
        Assert.False(dialogOperation.IsCompleted);
        Assert.False(shutdown.IsCompleted);

        Dispatcher.UIThread.RunJobs();

        await closeExecuted.Task.WaitAsync(TestContext.Current.CancellationToken);
        await shutdown.WaitAsync(TestContext.Current.CancellationToken);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => trackedOperation);
    }

    private static Task<bool> InvokeConfirmationAwaiter(
        Task<bool> dialogTask,
        Action requestClose,
        CancellationToken cancellationToken) =>
        DialogWindowHost.AwaitDialogResultAsync(dialogTask, requestClose, cancellationToken);
}
