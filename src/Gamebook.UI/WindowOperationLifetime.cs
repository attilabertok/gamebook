namespace Gamebook.UI;

public interface IWindowOperationLifetime
{
    CancellationToken OperationCancellationToken { get; }

    bool IsShutdownRequested { get; }

    Task TrackAsync(Func<CancellationToken, Task> operation);

    Task ShutdownAsync();
}

public sealed class WindowOperationLifetime : IWindowOperationLifetime, IDisposable
{
    private readonly Lock gate = new();
    private readonly CancellationTokenSource shutdownCancellation = new();
    private TaskCompletionSource? shutdownCompletion;
    private int activeOperations;
    private bool shutdownRequested;

    public CancellationToken OperationCancellationToken => shutdownCancellation.Token;

    public bool IsShutdownRequested
    {
        get
        {
            lock (gate)
            {
                return shutdownRequested;
            }
        }
    }

    public Task TrackAsync(Func<CancellationToken, Task> operation)
    {
        ArgumentNullException.ThrowIfNull(operation);

        CancellationToken cancellationToken;

        lock (gate)
        {
            if (shutdownRequested)
            {
                return Task.FromCanceled(shutdownCancellation.Token);
            }

            activeOperations++;
            cancellationToken = shutdownCancellation.Token;
        }

        return RunTrackedAsync(operation, cancellationToken);
    }

    public Task ShutdownAsync()
    {
        lock (gate)
        {
            if (!shutdownRequested)
            {
                shutdownRequested = true;
                shutdownCancellation.Cancel();
            }

            if (activeOperations == 0)
            {
                return Task.CompletedTask;
            }

            shutdownCompletion ??= new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            return shutdownCompletion.Task;
        }
    }

    public void Dispose() => shutdownCancellation.Dispose();

    private async Task RunTrackedAsync(Func<CancellationToken, Task> operation, CancellationToken cancellationToken)
    {
        try
        {
            await operation(cancellationToken);
        }
        finally
        {
            ReleaseOperation();
        }
    }

    private void ReleaseOperation()
    {
        TaskCompletionSource? completion = null;

        lock (gate)
        {
            activeOperations--;

            if (shutdownRequested && activeOperations == 0)
            {
                completion = shutdownCompletion;
                shutdownCompletion = null;
            }
        }

        completion?.TrySetResult();
    }
}

public sealed class ServiceProviderHost : IAsyncDisposable
{
    private readonly IDisposable? serviceProvider;
    private readonly IAsyncDisposable? asyncServiceProvider;
    private readonly IWindowOperationLifetime windowLifetime;
    private readonly Lock disposeGate = new();
    private Task? disposeTask;

    public ServiceProviderHost(object serviceProvider, IWindowOperationLifetime windowLifetime)
    {
        this.serviceProvider = serviceProvider as IDisposable;
        asyncServiceProvider = serviceProvider as IAsyncDisposable;

        if (this.serviceProvider is null && asyncServiceProvider is null)
        {
            throw new ArgumentException(
                "The service provider must implement IDisposable or IAsyncDisposable.",
                nameof(serviceProvider));
        }

        this.windowLifetime = windowLifetime ?? throw new ArgumentNullException(nameof(windowLifetime));
    }

    public ValueTask DisposeAsync()
    {
        lock (disposeGate)
        {
            disposeTask ??= DisposeCoreAsync();
            return new ValueTask(disposeTask);
        }
    }

    private async Task DisposeCoreAsync()
    {
        await windowLifetime.ShutdownAsync();
        if (asyncServiceProvider is not null)
        {
            await asyncServiceProvider.DisposeAsync();
        }
        else
        {
            serviceProvider!.Dispose();
        }
    }
}
