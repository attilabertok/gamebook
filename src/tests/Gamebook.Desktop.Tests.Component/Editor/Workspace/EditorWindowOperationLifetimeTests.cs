using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using FluentAssertions;
using Gamebook.Application.Authoring.Entries;
using Gamebook.Application.BookSwitching;
using Gamebook.Desktop.Testing.Common.BookSwitching;
using Gamebook.Domain.Entries;
using Gamebook.Editor.Dialogs;
using Gamebook.Editor.Drafts;
using Gamebook.Editor.Entries;
using Gamebook.Editor.Preview;
using Gamebook.Editor.TargetSelection;
using Gamebook.Editor.Workspace;
using EditorServiceProviderHost = Gamebook.UI.Windowing.ServiceProviderHost;
using EditorWindowOperationLifetime = Gamebook.UI.Windowing.WindowOperationLifetime;

namespace Gamebook.Desktop.Tests.Component.Editor.Workspace;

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

        (await result).Should().BeTrue();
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

        var exception = (await FluentActions.Awaiting(() => result).Should().ThrowExactlyAsync<InvalidOperationException>()).Which;
        exception.Message.Should().Be("Dialog failed.");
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

        (await selection).Should().BeNull();
        closeRequests.Should().Be(0);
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

        (await selection).Should().BeNull();
        closeRequests.Should().Be(0);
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
        await FluentActions.Awaiting(() => pickerOperation).Should().ThrowAsync<OperationCanceledException>();
        closeRequests.Should().Be(1);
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

        closeRequests.Should().Be(1);
        selection.IsCompleted.Should().BeFalse();

        dialogCompletion.TrySetResult(null);

        await FluentActions.Awaiting(() => selection).Should().ThrowAsync<OperationCanceledException>();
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

        dialogOperation.Should().NotBeNull();
        closeQueued.Task.IsCompleted.Should().BeTrue();
        closeExecuted.Task.IsCompleted.Should().BeFalse();
        dialogOperation.IsCompleted.Should().BeFalse();
        shutdown.IsCompleted.Should().BeFalse();

        Dispatcher.UIThread.RunJobs();

        await closeExecuted.Task.WaitAsync(TestContext.Current.CancellationToken);
        await shutdown.WaitAsync(TestContext.Current.CancellationToken);
        await FluentActions.Awaiting(() => pickerOperation).Should().ThrowAsync<OperationCanceledException>();
    }

    [AvaloniaFact]
    public async Task ShowErrorAsync_shutdown_waits_for_the_screen_dialog_to_close()
    {
        using var lifetime = new EditorWindowOperationLifetime();
        var operation = lifetime.TrackAsync(
            ct => new DialogService().ShowErrorAsync("Database locked.", ct));

        Dispatcher.UIThread.RunJobs();

        var shutdown = lifetime.ShutdownAsync();

        shutdown.IsCompleted.Should().BeFalse();

        Dispatcher.UIThread.RunJobs();

        await shutdown.WaitAsync(TestContext.Current.CancellationToken);
        await FluentActions.Awaiting(() => operation).Should().ThrowAsync<OperationCanceledException>();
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
                new EntryPreview(["Preview."], [], []),
                ct));
        Dispatcher.UIThread.RunJobs();

        var shutdown = lifetime.ShutdownAsync();

        shutdown.IsCompleted.Should().BeFalse();

        Dispatcher.UIThread.RunJobs();

        await shutdown.WaitAsync(TestContext.Current.CancellationToken);
        await FluentActions.Awaiting(() => operation).Should().ThrowAsync<OperationCanceledException>();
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

        shutdown.IsCompleted.Should().BeFalse();

        Dispatcher.UIThread.RunJobs();

        await shutdown.WaitAsync(TestContext.Current.CancellationToken);
        await FluentActions.Awaiting(() => operation).Should().ThrowAsync<OperationCanceledException>();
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

        dialog.IsVisible.Should().BeTrue();

        await lifetime.ShutdownAsync();
        Dispatcher.UIThread.RunJobs();

        await FluentActions.Awaiting(() => pickerOperation).Should().ThrowAsync<OperationCanceledException>();
        dialog.IsVisible.Should().BeFalse();
        owner.Close();
    }

    [AvaloniaFact]
    public async Task ConfirmationDialog_shutdown_closes_an_open_dialog_and_releases_the_tracked_operation()
    {
        using var lifetime = new EditorWindowOperationLifetime();
        var owner = new Window();
        var dialog = new ConfirmationDialog(new Gamebook.UI.Dialogs.ConfirmationRequest("Delete entry", "Delete this entry?", "Delete", "Cancel"));

        owner.Show();
        var confirmationOperation = lifetime.TrackAsync(ct => dialog.ShowDialogAsync(owner, ct));
        Dispatcher.UIThread.RunJobs();

        dialog.IsVisible.Should().BeTrue();

        await lifetime.ShutdownAsync();
        Dispatcher.UIThread.RunJobs();

        await FluentActions.Awaiting(() => confirmationOperation).Should().ThrowAsync<OperationCanceledException>();
        dialog.IsVisible.Should().BeFalse();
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
        var dialog = new InboundReferencesDialog(new EntryHasInboundReferences(
            target,
            [new EntryReference(source, "Open the library")]));

        owner.Show();
        var inboundReferencesOperation = lifetime.TrackAsync(ct => dialog.ShowDialogAsync(owner, ct));
        Dispatcher.UIThread.RunJobs();

        dialog.IsVisible.Should().BeTrue();

        await lifetime.ShutdownAsync();
        Dispatcher.UIThread.RunJobs();

        await FluentActions.Awaiting(() => inboundReferencesOperation).Should().ThrowAsync<OperationCanceledException>();
        dialog.IsVisible.Should().BeFalse();
        owner.Close();
    }

    [Fact]
    public async Task SessionRootSwitchCoordinator_retains_a_usable_active_root_when_candidate_initial_load_fails_after_validation()
    {
        var events = new List<string>();
        var oldProvider = new FakeAsyncDisposableProvider(events);
        var oldLifetime = new EditorWindowOperationLifetime();
        var oldRoot = new SessionRoot("old", new EditorServiceProviderHost(oldProvider, oldLifetime));
        var lifecycle = new TestSessionRootLifecycle<SessionRoot>(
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
            root => root.Host.DisposeAsync());
        var coordinator = new SessionRootSwitchCoordinator<SessionRoot>(oldRoot, lifecycle);
        var candidateProvider = new FakeAsyncDisposableProvider(events);
        var candidateRoot = new SessionRoot(
            "candidate",
            new EditorServiceProviderHost(candidateProvider, new EditorWindowOperationLifetime()));
        var validationSucceeded = false;

        await FluentActions.Awaiting(() => coordinator.SwitchAsync(
                _ =>
                {
                    validationSucceeded = true;
                    return Task.FromResult(candidateRoot);
                },
                TestContext.Current.CancellationToken)).Should().ThrowExactlyAsync<InvalidOperationException>();

        validationSucceeded.Should().BeTrue();
        coordinator.ActiveRoot.Should().BeSameAs(oldRoot);
        oldProvider.IsDisposed.Should().BeFalse();
        candidateProvider.IsDisposed.Should().BeTrue();
        events.Should().NotContain("quiesce:old");
        events.Should().NotContain("promote:candidate");

        var oldRootOperationRan = false;
        await oldLifetime.TrackAsync(
            _ =>
            {
                oldRootOperationRan = true;
                return Task.CompletedTask;
            });

        oldRootOperationRan.Should().BeTrue();
        await oldRoot.Host.DisposeAsync();
    }

    [Fact]
    public async Task SessionRootSwitchCoordinator_retains_the_active_root_on_candidate_failure_and_quiesces_an_inflight_save_before_promoting()
    {
        var events = new List<string>();
        var oldProvider = new FakeAsyncDisposableProvider(events);
        var oldLifetime = new EditorWindowOperationLifetime();
        var oldRoot = new SessionRoot("old", new EditorServiceProviderHost(oldProvider, oldLifetime));
        var lifecycle = new TestSessionRootLifecycle<SessionRoot>(
            static (_, _) => Task.CompletedTask,
            root => root.Host.DisposeAsync().AsTask(),
            root =>
            {
                events.Add($"promote:{root.Name}");
                return Task.CompletedTask;
            },
            root => root.Host.DisposeAsync());
        var coordinator = new SessionRootSwitchCoordinator<SessionRoot>(oldRoot, lifecycle);

        await FluentActions.Awaiting(() => coordinator.SwitchAsync(
                _ => Task.FromException<SessionRoot>(new InvalidOperationException("candidate failed")),
                TestContext.Current.CancellationToken)).Should().ThrowExactlyAsync<InvalidOperationException>();

        coordinator.ActiveRoot.Should().BeSameAs(oldRoot);
        oldProvider.IsDisposed.Should().BeFalse();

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
            TestContext.Current.CancellationToken);

        await cleanupStarted.Task.WaitAsync(TestContext.Current.CancellationToken);
        switchTask.IsCompleted.Should().BeFalse();
        oldProvider.IsDisposed.Should().BeFalse();
        coordinator.ActiveRoot.Name.Should().Be("old");

        releaseCleanup.TrySetResult();
        await FluentActions.Awaiting(() => save).Should().ThrowAsync<OperationCanceledException>();
        await switchTask;

        coordinator.ActiveRoot.Should().BeSameAs(candidateRoot);
        events.Should().Equal(["save-start", "save-cleanup-start", "save-cleanup-complete", "dispose-async", "promote:candidate"]);

        await candidateRoot.Host.DisposeAsync();
    }

    [Fact]
    public async Task SessionRootSwitchCoordinator_promotes_when_cancellation_arrives_during_quiescence()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var active = new object();
        var candidate = new object();
        var lifecycle = new TestSessionRootLifecycle<object>(
            (_, token) =>
            {
                token.Should().Be(cancellation.Token);
                return Task.CompletedTask;
            },
            _ =>
            {
                cancellation.Cancel();
                return Task.CompletedTask;
            },
            _ => Task.CompletedTask,
            _ => throw new InvalidOperationException("The promoted candidate was disposed."));
        var coordinator = new SessionRootSwitchCoordinator<object>(active, lifecycle);

        await coordinator.SwitchAsync(_ => Task.FromResult(candidate), cancellation.Token);

        coordinator.ActiveRoot.Should().BeSameAs(candidate);
    }

    [Fact]
    public async Task SessionRootSwitchCoordinator_preserves_a_preparation_failure_when_disposal_also_fails()
    {
        var active = new object();
        var preparationFailure = new IOException("Unable to prepare candidate.");
        var disposed = false;
        var lifecycle = new TestSessionRootLifecycle<object>(
            (_, _) => Task.FromException(preparationFailure),
            _ => throw new InvalidOperationException("Active root quiesced."),
            _ => throw new InvalidOperationException("Candidate promoted."),
            _ =>
            {
                disposed = true;
                throw new InvalidOperationException("Unable to dispose candidate.");
            });
        var coordinator = new SessionRootSwitchCoordinator<object>(active, lifecycle);

        var exception = await Assert.ThrowsAsync<IOException>(
            () => coordinator.SwitchAsync(_ => Task.FromResult(new object()), TestContext.Current.CancellationToken));

        exception.Should().BeSameAs(preparationFailure);
        disposed.Should().BeTrue();
        coordinator.ActiveRoot.Should().BeSameAs(active);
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

        provider.IsDisposed.Should().BeFalse();
        disposal.IsCompleted.Should().BeFalse();

        releaseCleanup.TrySetResult();
        await FluentActions.Awaiting(() => operation).Should().ThrowAsync<OperationCanceledException>();
        await disposal;

        provider.IsDisposed.Should().BeTrue();
        events.Should().Equal(["dispose-async"]);
    }

    [Fact]
    public async Task UiOperationGuard_does_not_show_an_error_dialog_after_shutdown()
    {
        var dialogService = new RecordingDialogService();
        var guard = new UiOperationGuard(dialogService);
        using var shutdown = new CancellationTokenSource();

        var completed = await guard.RunAsync(
            _ =>
            {
                shutdown.Cancel();
                throw new InvalidOperationException("database locked");
            },
            cancellationToken: shutdown.Token);

        completed.Should().BeFalse();
        dialogService.Messages.Should().BeEmpty();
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

        public Task ShowErrorAsync(string message, CancellationToken cancellationToken = default)
        {
            Messages.Add(message);
            return Task.CompletedTask;
        }
    }

    private sealed record SessionRoot(string Name, EditorServiceProviderHost Host);
}
