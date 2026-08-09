using Gamebook.Editor;
using Gamebook.Editor.Services;

namespace Gamebook.Desktop.Tests.Editor;

public sealed class EditorWindowOperationLifetimeTests
{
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
}
