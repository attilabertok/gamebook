using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Gamebook.Application;
using Gamebook.Application.Authoring;
using Gamebook.Domain;
using Gamebook.Editor;
using Gamebook.Editor.Services;
using Gamebook.Editor.ViewModels;
using Gamebook.Editor.Views;
using EditorServiceProviderHost = Gamebook.UI.ServiceProviderHost;
using EditorWindowOperationLifetime = Gamebook.UI.WindowOperationLifetime;

namespace Gamebook.Desktop.Tests.Editor;

[Collection(nameof(AvaloniaTestCollection))]
public sealed class EditorWindowOperationLifetimeTests
{
    [Fact]
    public async Task TargetPickerDialogAwaiter_returns_the_normal_dialog_result()
    {
        var dialogCompletion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        var result = ModalDialogOperation.AwaitResultAsync(
            dialogCompletion.Task,
            static () => { },
            TestContext.Current.CancellationToken);

        dialogCompletion.TrySetResult(true);

        Assert.True(await result);
    }

    [Fact]
    public async Task TargetPickerDialogAwaiter_propagates_dialog_faults()
    {
        var dialogCompletion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        var result = ModalDialogOperation.AwaitResultAsync(
            dialogCompletion.Task,
            static () => { },
            TestContext.Current.CancellationToken);

        dialogCompletion.TrySetException(new InvalidOperationException("Dialog failed."));

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => result);
        Assert.Equal("Dialog failed.", exception.Message);
    }

    [Fact]
    public async Task TargetPickerDialog_user_cancellation_returns_no_selection_without_a_close_request()
    {
        var dialogCompletion = new TaskCompletionSource<TargetPickerDialogResult?>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var closeRequests = 0;

        var selection = ModalDialogOperation.AwaitResultAsync(
            dialogCompletion.Task,
            () => closeRequests++,
            TestContext.Current.CancellationToken);

        dialogCompletion.TrySetResult(null);

        Assert.Null(await selection);
        Assert.Equal(0, closeRequests);
    }

    [Fact]
    public async Task TargetPickerDialog_user_close_wins_over_later_shutdown_cancellation()
    {
        var dialogCompletion = new TaskCompletionSource<TargetPickerDialogResult?>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        using var shutdown = new CancellationTokenSource();
        var closeRequests = 0;

        var selection = ModalDialogOperation.AwaitResultAsync(
            dialogCompletion.Task,
            () => closeRequests++,
            shutdown.Token);

        dialogCompletion.TrySetResult(null);
        shutdown.Cancel();

        Assert.Null(await selection);
        Assert.Equal(0, closeRequests);
    }

    [Fact]
    public async Task TargetPickerDialog_shutdown_cancellation_closes_the_picker_and_releases_the_tracked_operation()
    {
        var dialogCompletion = new TaskCompletionSource<TargetPickerDialogResult?>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        using var lifetime = new EditorWindowOperationLifetime();
        var closeRequests = 0;
        var pickerOperation = lifetime.TrackAsync(
            ct => ModalDialogOperation.AwaitResultAsync(
                dialogCompletion.Task,
                () =>
                {
                    closeRequests++;
                    dialogCompletion.TrySetResult(null);
                },
                ct));

        var shutdown = lifetime.ShutdownAsync();

        await shutdown.WaitAsync(TestContext.Current.CancellationToken);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pickerOperation);
        Assert.Equal(1, closeRequests);
    }

    [Fact]
    public async Task TargetPickerDialog_shutdown_cancellation_completes_after_the_dialog_closes()
    {
        var dialogCompletion = new TaskCompletionSource<TargetPickerDialogResult?>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        using var shutdown = new CancellationTokenSource();
        var closeRequests = 0;

        var selection = ModalDialogOperation.AwaitResultAsync(
            dialogCompletion.Task,
            () => closeRequests++,
            shutdown.Token);

        shutdown.Cancel();

        Assert.Equal(1, closeRequests);
        Assert.False(selection.IsCompleted);

        dialogCompletion.TrySetResult(null);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => selection);
    }

    [AvaloniaFact]
    public async Task TargetPickerDialog_shutdown_waits_for_a_queued_close_before_releasing_the_tracked_operation()
    {
        var dialogCompletion = new TaskCompletionSource<TargetPickerDialogResult?>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var closeQueued = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var closeExecuted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var lifetime = new EditorWindowOperationLifetime();
        Task<TargetPickerDialogResult?>? dialogOperation = null;
        var pickerOperation = lifetime.TrackAsync(
            ct =>
            {
                dialogOperation = ModalDialogOperation.AwaitResultAsync(
                    dialogCompletion.Task,
                    () =>
                    {
                        closeQueued.TrySetResult();
                        Dispatcher.UIThread.Post(
                            () =>
                            {
                                closeExecuted.TrySetResult();
                                dialogCompletion.TrySetResult(null);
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
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pickerOperation);
    }

    [AvaloniaFact]
    public async Task ShowErrorAsync_shutdown_waits_for_the_screen_dialog_to_close()
    {
        using var lifetime = new EditorWindowOperationLifetime();
        var operation = lifetime.TrackAsync(
            ct => new DialogService().ShowErrorAsync("Database locked.", ct));

        Dispatcher.UIThread.RunJobs();

        var shutdown = lifetime.ShutdownAsync();

        Assert.False(shutdown.IsCompleted);

        Dispatcher.UIThread.RunJobs();

        await shutdown.WaitAsync(TestContext.Current.CancellationToken);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => operation);
    }

    [AvaloniaFact]
    public async Task PreviewDialog_shutdown_waits_for_the_dialog_to_close()
    {
        using var lifetime = new EditorWindowOperationLifetime();
        var owner = new Window();
        owner.Show();
        var operation = lifetime.TrackAsync(
            ct => new DialogService().ShowPreviewAsync(
                owner,
                new EntryPreview(["Preview."], []),
                ct));
        Dispatcher.UIThread.RunJobs();

        var shutdown = lifetime.ShutdownAsync();

        Assert.False(shutdown.IsCompleted);

        Dispatcher.UIThread.RunJobs();

        await shutdown.WaitAsync(TestContext.Current.CancellationToken);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => operation);
        owner.Close();
    }

    [AvaloniaFact]
    public async Task UnsavedChangesDialog_shutdown_waits_for_the_dialog_to_close()
    {
        using var lifetime = new EditorWindowOperationLifetime();
        var owner = new Window();
        owner.Show();
        var operation = lifetime.TrackAsync(
            ct => new EditorDraftConfirmationService().ConfirmUnsavedChangesAsync(owner, ct));
        Dispatcher.UIThread.RunJobs();

        var shutdown = lifetime.ShutdownAsync();

        Assert.False(shutdown.IsCompleted);

        Dispatcher.UIThread.RunJobs();

        await shutdown.WaitAsync(TestContext.Current.CancellationToken);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => operation);
        owner.Close();
    }

    [AvaloniaFact]
    public async Task TargetPickerDialog_shutdown_closes_an_open_picker_without_user_action()
    {
        using var lifetime = new EditorWindowOperationLifetime();
        var owner = new Window();
        var dialog = new TargetPickerDialog();

        owner.Show();
        var pickerOperation = lifetime.TrackAsync(ct => dialog.ShowDialogAsync(owner, ct));
        Dispatcher.UIThread.RunJobs();

        Assert.True(dialog.IsVisible);

        await lifetime.ShutdownAsync();
        Dispatcher.UIThread.RunJobs();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pickerOperation);
        Assert.False(dialog.IsVisible);
        owner.Close();
    }

    [AvaloniaFact]
    public async Task ConfirmationDialog_shutdown_closes_an_open_dialog_and_releases_the_tracked_operation()
    {
        using var lifetime = new EditorWindowOperationLifetime();
        var owner = new Window();
        var dialog = new ConfirmationDialog("Delete entry", "Delete this entry?", "Delete");

        owner.Show();
        var confirmationOperation = lifetime.TrackAsync(ct => dialog.ShowDialogAsync(owner, ct));
        Dispatcher.UIThread.RunJobs();

        Assert.True(dialog.IsVisible);

        await lifetime.ShutdownAsync();
        Dispatcher.UIThread.RunJobs();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => confirmationOperation);
        Assert.False(dialog.IsVisible);
        owner.Close();
    }

    [AvaloniaFact]
    public async Task InboundReferencesDialog_shutdown_closes_an_open_dialog_and_releases_the_tracked_operation()
    {
        using var lifetime = new EditorWindowOperationLifetime();
        var owner = new Window();
        var target = new EntryId(
            new ActId("Act A"),
            new ChapterId("Chapter 1"),
            new SceneId("Scene East"),
            new EntryCode("2A"));
        var source = new EntryId(
            new ActId("Act A"),
            new ChapterId("Chapter 1"),
            new SceneId("Scene East"),
            new EntryCode("2B"));
        var dialog = new InboundReferencesDialog(
            target,
            [new EntryReference(source, "Open the library")]);

        owner.Show();
        var inboundReferencesOperation = lifetime.TrackAsync(ct => dialog.ShowDialogAsync(owner, ct));
        Dispatcher.UIThread.RunJobs();

        Assert.True(dialog.IsVisible);

        await lifetime.ShutdownAsync();
        Dispatcher.UIThread.RunJobs();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => inboundReferencesOperation);
        Assert.False(dialog.IsVisible);
        owner.Close();
    }

    [Fact]
    public async Task SessionRootSwitchCoordinator_retains_a_usable_active_root_when_candidate_initial_load_fails_after_validation()
    {
        var events = new List<string>();
        var oldProvider = new FakeAsyncDisposableProvider(events);
        var oldLifetime = new EditorWindowOperationLifetime();
        var oldRoot = new SessionRoot("old", new EditorServiceProviderHost(oldProvider, oldLifetime));
        var coordinator = new SessionRootSwitchCoordinator<SessionRoot>(oldRoot);
        var candidateProvider = new FakeAsyncDisposableProvider(events);
        var candidateRoot = new SessionRoot(
            "candidate",
            new EditorServiceProviderHost(candidateProvider, new EditorWindowOperationLifetime()));
        var validationSucceeded = false;

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => coordinator.SwitchAsync(
                _ =>
                {
                    validationSucceeded = true;
                    return Task.FromResult(candidateRoot);
                },
                (_, _) => Task.FromException(new InvalidOperationException("initial load failed")),
                root =>
                {
                    events.Add($"quiesce:{root.Name}");
                    return root.Host.DisposeAsync().AsTask();
                },
                root =>
                {
                    events.Add($"promote:{root.Name}");
                    return Task.CompletedTask;
                },
                root => root.Host.DisposeAsync(),
                TestContext.Current.CancellationToken));

        Assert.True(validationSucceeded);
        Assert.Same(oldRoot, coordinator.ActiveRoot);
        Assert.False(oldProvider.IsDisposed);
        Assert.True(candidateProvider.IsDisposed);
        Assert.DoesNotContain("quiesce:old", events);
        Assert.DoesNotContain("promote:candidate", events);

        var oldRootOperationRan = false;
        await oldLifetime.TrackAsync(
            _ =>
            {
                oldRootOperationRan = true;
                return Task.CompletedTask;
            });

        Assert.True(oldRootOperationRan);
        await oldRoot.Host.DisposeAsync();
    }

    [Fact]
    public async Task SessionRootSwitchCoordinator_retains_the_active_root_on_candidate_failure_and_quiesces_an_inflight_save_before_promoting()
    {
        var events = new List<string>();
        var oldProvider = new FakeAsyncDisposableProvider(events);
        var oldLifetime = new EditorWindowOperationLifetime();
        var oldRoot = new SessionRoot("old", new EditorServiceProviderHost(oldProvider, oldLifetime));
        var coordinator = new SessionRootSwitchCoordinator<SessionRoot>(oldRoot);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => coordinator.SwitchAsync(
                _ => Task.FromException<SessionRoot>(new InvalidOperationException("candidate failed")),
                static (_, _) => Task.CompletedTask,
                root => root.Host.DisposeAsync().AsTask(),
                root =>
                {
                    events.Add($"promote:{root.Name}");
                    return Task.CompletedTask;
                },
                root => root.Host.DisposeAsync(),
                TestContext.Current.CancellationToken));

        Assert.Same(oldRoot, coordinator.ActiveRoot);
        Assert.False(oldProvider.IsDisposed);

        var saveStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var cleanupStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseCleanup = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var save = oldLifetime.TrackAsync(
            async ct =>
            {
                events.Add("save-start");
                saveStarted.TrySetResult();

                try
                {
                    await Task.Delay(Timeout.InfiniteTimeSpan, ct);
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    events.Add("save-cleanup-start");
                    cleanupStarted.TrySetResult();
                    await releaseCleanup.Task;
                    events.Add("save-cleanup-complete");
                    throw;
                }
            });
        await saveStarted.Task.WaitAsync(TestContext.Current.CancellationToken);

        var candidateProvider = new FakeAsyncDisposableProvider(events);
        var candidateRoot = new SessionRoot(
            "candidate",
            new EditorServiceProviderHost(candidateProvider, new EditorWindowOperationLifetime()));
        var switchTask = coordinator.SwitchAsync(
            _ => Task.FromResult(candidateRoot),
            static (_, _) => Task.CompletedTask,
            root => root.Host.DisposeAsync().AsTask(),
            root =>
            {
                events.Add($"promote:{root.Name}");
                return Task.CompletedTask;
            },
            root => root.Host.DisposeAsync(),
            TestContext.Current.CancellationToken);

        await cleanupStarted.Task.WaitAsync(TestContext.Current.CancellationToken);
        Assert.False(switchTask.IsCompleted);
        Assert.False(oldProvider.IsDisposed);
        Assert.Equal("old", coordinator.ActiveRoot.Name);

        releaseCleanup.TrySetResult();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => save);
        await switchTask;

        Assert.Same(candidateRoot, coordinator.ActiveRoot);
        Assert.Equal(
            ["save-start", "save-cleanup-start", "save-cleanup-complete", "dispose-async", "promote:candidate"],
            events);

        await candidateRoot.Host.DisposeAsync();
    }

    [Fact]
    public async Task EditorServiceProviderHost_cancels_operations_and_waits_for_cleanup_before_disposing_the_provider()
    {
        var events = new List<string>();
        var provider = new FakeAsyncDisposableProvider(events);
        var lifetime = new EditorWindowOperationLifetime();
        var operationStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var cleanupStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseCleanup = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var host = new EditorServiceProviderHost(provider, lifetime);
        var operation = lifetime.TrackAsync(
            async ct =>
            {
                operationStarted.TrySetResult();

                try
                {
                    await Task.Delay(Timeout.InfiniteTimeSpan, ct);
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    cleanupStarted.TrySetResult();
                    await releaseCleanup.Task;
                    throw;
                }
            });

        await operationStarted.Task.WaitAsync(TestContext.Current.CancellationToken);

        var disposal = host.DisposeAsync().AsTask();
        await cleanupStarted.Task.WaitAsync(TestContext.Current.CancellationToken);

        Assert.False(provider.IsDisposed);
        Assert.False(disposal.IsCompleted);

        releaseCleanup.TrySetResult();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => operation);
        await disposal;

        Assert.True(provider.IsDisposed);
        Assert.Equal(["dispose-async"], events);
    }

    [Fact]
    public async Task UiOperationGuard_does_not_show_an_error_dialog_after_shutdown()
    {
        var dialogService = new RecordingDialogService();
        var guard = new Gamebook.Editor.UiOperationGuard(dialogService);
        using var shutdown = new CancellationTokenSource();

        var completed = await guard.RunAsync(
            _ =>
            {
                shutdown.Cancel();
                throw new InvalidOperationException("database locked");
            },
            shutdown.Token);

        Assert.False(completed);
        Assert.Empty(dialogService.Messages);
    }

    private sealed class FakeAsyncDisposableProvider(List<string> events) : IDisposable, IAsyncDisposable
    {
        public bool IsDisposed { get; private set; }

        public void Dispose() => throw new Xunit.Sdk.XunitException("Synchronous disposal was not expected.");

        public ValueTask DisposeAsync()
        {
            IsDisposed = true;
            events.Add("dispose-async");
            return ValueTask.CompletedTask;
        }
    }

    private sealed class RecordingDialogService : IDialogService
    {
        public List<string> Messages { get; } = [];

        public Task ShowErrorAsync(string message, CancellationToken ct)
        {
            Messages.Add(message);
            return Task.CompletedTask;
        }

    }

    private sealed record SessionRoot(string Name, EditorServiceProviderHost Host);
}
