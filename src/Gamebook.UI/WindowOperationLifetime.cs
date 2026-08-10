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

public sealed class ServiceProviderHost(object serviceProvider, IWindowOperationLifetime windowLifetime) : IAsyncDisposable
{
    private readonly IDisposable serviceProvider = serviceProvider as IDisposable
        ?? throw new ArgumentException("The service provider must implement IDisposable.", nameof(serviceProvider));
    private readonly IAsyncDisposable? asyncServiceProvider = serviceProvider as IAsyncDisposable;
    private readonly IWindowOperationLifetime windowLifetime =
        windowLifetime ?? throw new ArgumentNullException(nameof(windowLifetime));
    private readonly TaskCompletionSource disposeCompletion = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int disposeStarted;

    public ValueTask DisposeAsync()
    {
        return Interlocked.Exchange(ref disposeStarted, 1) != 0
            ? new ValueTask(disposeCompletion.Task)
            : new ValueTask(DisposeCoreAsync());
    }

    private async Task DisposeCoreAsync()
    {
        try
        {
            await windowLifetime.ShutdownAsync();
            if (asyncServiceProvider is not null)
            {
                await asyncServiceProvider.DisposeAsync();
            }
            else
            {
                serviceProvider.Dispose();
            }
        }
        finally
        {
            disposeCompletion.TrySetResult();
        }
    }
}
