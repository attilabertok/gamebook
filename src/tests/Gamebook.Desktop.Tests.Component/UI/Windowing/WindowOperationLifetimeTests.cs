using FluentAssertions;
using Gamebook.UI.Windowing;

namespace Gamebook.Desktop.Tests.Component.UI.Windowing;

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

        lifetime.OperationCancellationToken.IsCancellationRequested.Should().BeTrue();
        await FluentActions.Awaiting(() => operation).Should().ThrowAsync<OperationCanceledException>();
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

        shutdown.IsCompleted.Should().BeFalse();

        releaseCleanup.TrySetResult();

        await FluentActions.Awaiting(() => operation).Should().ThrowAsync<OperationCanceledException>();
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

        await FluentActions.Awaiting(() => operation).Should().ThrowAsync<OperationCanceledException>();
        operationRan.Should().BeFalse();
    }

    [Fact]
    public async Task ServiceProviderHost_disposes_once_when_disposed_multiple_times()
    {
        using var lifetime = new WindowOperationLifetime();
        var provider = new AsyncDisposableProvider();
        var host = new ServiceProviderHost(provider, lifetime);

        await Task.WhenAll(host.DisposeAsync().AsTask(), host.DisposeAsync().AsTask());

        provider.AsyncDisposeCount.Should().Be(1);
    }

    [Fact]
    public async Task ServiceProviderHost_disposes_synchronous_providers()
    {
        using var lifetime = new WindowOperationLifetime();
        var provider = new SynchronousDisposableProvider();
        var host = new ServiceProviderHost(provider, lifetime);

        await host.DisposeAsync();

        provider.DisposeCount.Should().Be(1);
    }

    [Fact]
    public async Task ServiceProviderHost_prefers_asynchronous_provider_disposal()
    {
        using var lifetime = new WindowOperationLifetime();
        var provider = new AsyncDisposableProvider();
        var host = new ServiceProviderHost(provider, lifetime);

        await host.DisposeAsync();

        provider.DisposeCount.Should().Be(0);
        provider.AsyncDisposeCount.Should().Be(1);
    }

    [Fact]
    public async Task ServiceProviderHost_disposes_asynchronous_only_providers()
    {
        using var lifetime = new WindowOperationLifetime();
        var provider = new AsynchronousOnlyDisposableProvider();
        var host = new ServiceProviderHost(provider, lifetime);

        await host.DisposeAsync();

        provider.AsyncDisposeCount.Should().Be(1);
    }

    [Fact]
    public async Task ServiceProviderHost_propagates_disposal_failure_to_concurrent_callers()
    {
        using var lifetime = new WindowOperationLifetime();
        var provider = new BlockingThrowingAsyncDisposableProvider();
        var host = new ServiceProviderHost(provider, lifetime);

        var firstDispose = host.DisposeAsync().AsTask();
        await provider.DisposalStarted.Task.WaitAsync(TestContext.Current.CancellationToken);
        var secondDispose = host.DisposeAsync().AsTask();

        provider.ReleaseDisposal.TrySetResult();

        await FluentActions.Awaiting(() => firstDispose).Should().ThrowExactlyAsync<InvalidOperationException>();
        await FluentActions.Awaiting(() => secondDispose).Should().ThrowExactlyAsync<InvalidOperationException>();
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

    private sealed class AsynchronousOnlyDisposableProvider : IAsyncDisposable
    {
        public int AsyncDisposeCount { get; private set; }

        public ValueTask DisposeAsync()
        {
            AsyncDisposeCount++;
            return ValueTask.CompletedTask;
        }
    }

    private sealed class BlockingThrowingAsyncDisposableProvider : IAsyncDisposable
    {
        public TaskCompletionSource DisposalStarted { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource ReleaseDisposal { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async ValueTask DisposeAsync()
        {
            DisposalStarted.TrySetResult();
            await ReleaseDisposal.Task;
            throw new InvalidOperationException("Provider disposal failed.");
        }
    }
}
