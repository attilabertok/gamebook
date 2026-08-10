using Gamebook.UI;

namespace Gamebook.UI.Tests;

public sealed class WindowOperationLifetimeTests
{
    [Fact]
    public async Task ShutdownAsync_cancels_tracked_operations()
    {
        using var lifetime = new WindowOperationLifetime();
        var operationStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var operation = lifetime.TrackAsync(
            async ct =>
            {
                operationStarted.TrySetResult();
                await Task.Delay(Timeout.InfiniteTimeSpan, ct);
            });

        await operationStarted.Task.WaitAsync(TestContext.Current.CancellationToken);
        await lifetime.ShutdownAsync();

        Assert.True(lifetime.OperationCancellationToken.IsCancellationRequested);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => operation);
    }

    [Fact]
    public async Task ShutdownAsync_waits_for_tracked_operation_cleanup()
    {
        using var lifetime = new WindowOperationLifetime();
        var operationStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var cleanupStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseCleanup = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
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

        var shutdown = lifetime.ShutdownAsync();
        await cleanupStarted.Task.WaitAsync(TestContext.Current.CancellationToken);

        Assert.False(shutdown.IsCompleted);

        releaseCleanup.TrySetResult();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => operation);
        await shutdown;
    }

    [Fact]
    public async Task TrackAsync_rejects_operations_after_shutdown()
    {
        using var lifetime = new WindowOperationLifetime();
        var operationRan = false;

        await lifetime.ShutdownAsync();

        var operation = lifetime.TrackAsync(
            _ =>
            {
                operationRan = true;
                return Task.CompletedTask;
            });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => operation);
        Assert.False(operationRan);
    }

    [Fact]
    public async Task ServiceProviderHost_disposes_once_when_disposed_multiple_times()
    {
        using var lifetime = new WindowOperationLifetime();
        var provider = new AsyncDisposableProvider();
        var host = new ServiceProviderHost(provider, lifetime);

        await Task.WhenAll(host.DisposeAsync().AsTask(), host.DisposeAsync().AsTask());

        Assert.Equal(1, provider.AsyncDisposeCount);
    }

    [Fact]
    public async Task ServiceProviderHost_disposes_synchronous_providers()
    {
        using var lifetime = new WindowOperationLifetime();
        var provider = new SynchronousDisposableProvider();
        var host = new ServiceProviderHost(provider, lifetime);

        await host.DisposeAsync();

        Assert.Equal(1, provider.DisposeCount);
    }

    [Fact]
    public async Task ServiceProviderHost_prefers_asynchronous_provider_disposal()
    {
        using var lifetime = new WindowOperationLifetime();
        var provider = new AsyncDisposableProvider();
        var host = new ServiceProviderHost(provider, lifetime);

        await host.DisposeAsync();

        Assert.Equal(0, provider.DisposeCount);
        Assert.Equal(1, provider.AsyncDisposeCount);
    }

    private sealed class SynchronousDisposableProvider : IDisposable
    {
        public int DisposeCount { get; private set; }

        public void Dispose() => DisposeCount++;
    }

    private sealed class AsyncDisposableProvider : IDisposable, IAsyncDisposable
    {
        public int DisposeCount { get; private set; }

        public int AsyncDisposeCount { get; private set; }

        public void Dispose() => DisposeCount++;

        public ValueTask DisposeAsync()
        {
            AsyncDisposeCount++;
            return ValueTask.CompletedTask;
        }
    }
}
