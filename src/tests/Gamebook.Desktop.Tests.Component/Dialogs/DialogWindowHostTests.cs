using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using FluentAssertions;
using Gamebook.Desktop.Dialogs;
using Gamebook.UI.Windowing;

namespace Gamebook.Desktop.Tests.Component.Dialogs;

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

        (await confirmation).Should().BeTrue();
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

        var exception = (await FluentActions.Awaiting(() => confirmation).Should().ThrowExactlyAsync<InvalidOperationException>()).Which;
        exception.Message.Should().Be("Dialog failed.");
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

        (await confirmation).Should().BeFalse();
        closeRequests.Should().Be(0);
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

        (await confirmation).Should().BeFalse();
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

        await FluentActions.Awaiting(() => confirmation).Should().ThrowAsync<OperationCanceledException>();
        closeRequests.Should().Be(1);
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

        await FluentActions.Awaiting(() => confirmation).Should().ThrowAsync<OperationCanceledException>();
        closeRequests.Should().Be(1);
    }

    [AvaloniaFact]
    public async Task ShowConfirmationAsync_shutdown_from_a_background_thread_dispatches_dialog_close_to_the_ui_thread()
    {
        var uiThreadId = Environment.CurrentManagedThreadId;
        var owner = new Window();
        var dialog = new Gamebook.UI.Dialogs.ConfirmationDialog();
        int? closedThreadId = null;
        dialog.Closed += (_, _) => closedThreadId = Environment.CurrentManagedThreadId;
        using var shutdown = new CancellationTokenSource();

        try
        {
            owner.Show();
            var confirmation = new Gamebook.UI.Dialogs.DialogHost().ShowConfirmationAsync(dialog, owner, shutdown.Token);
            Dispatcher.UIThread.RunJobs();

            dialog.IsVisible.Should().BeTrue();

            await Task.Run(shutdown.Cancel);

            await FluentActions.Awaiting(() => confirmation).Should().ThrowAsync<OperationCanceledException>();
            closedThreadId.Should().Be(uiThreadId);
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

        dialogOperation.Should().NotBeNull();
        closeQueued.Task.IsCompleted.Should().BeTrue();
        closeExecuted.Task.IsCompleted.Should().BeFalse();
        dialogOperation.IsCompleted.Should().BeFalse();
        shutdown.IsCompleted.Should().BeFalse();

        Dispatcher.UIThread.RunJobs();

        await closeExecuted.Task.WaitAsync(TestContext.Current.CancellationToken);
        await shutdown.WaitAsync(TestContext.Current.CancellationToken);
        await FluentActions.Awaiting(() => trackedOperation).Should().ThrowAsync<OperationCanceledException>();
    }

    private static Task<bool> InvokeConfirmationAwaiter(
        Task<bool> dialogTask,
        Action requestClose,
        CancellationToken cancellationToken = default) =>
        DialogWindowHost.AwaitDialogResultAsync(dialogTask, requestClose, cancellationToken);
}
