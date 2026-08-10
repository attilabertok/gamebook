namespace Gamebook.Editor;

public interface IEditorWindowOperationLifetime
{
    CancellationToken OperationCancellationToken { get; }

    bool IsShutdownRequested { get; }

    Task TrackAsync(Func<CancellationToken, Task> operation);

    Task ShutdownAsync();
}

internal sealed class EditorWindowOperationLifetime : IEditorWindowOperationLifetime, IDisposable
{
    private readonly object gate = new();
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
        TaskCompletionSource? shutdownCompletion = null;

        lock (gate)
        {
            activeOperations--;

            if (shutdownRequested && activeOperations == 0)
            {
                shutdownCompletion = this.shutdownCompletion;
                this.shutdownCompletion = null;
            }
        }

        shutdownCompletion?.TrySetResult();
    }
}

public sealed class EditorServiceProviderHost(object serviceProvider, IEditorWindowOperationLifetime windowLifetime) : IAsyncDisposable
{
    private readonly IDisposable serviceProvider = serviceProvider as IDisposable
        ?? throw new ArgumentException("The service provider must implement IDisposable.", nameof(serviceProvider));
    private readonly IAsyncDisposable? asyncServiceProvider = serviceProvider as IAsyncDisposable;
    private readonly IEditorWindowOperationLifetime windowLifetime =
        windowLifetime ?? throw new ArgumentNullException(nameof(windowLifetime));
    private readonly TaskCompletionSource disposeCompletion = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int disposeStarted;

    public ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref disposeStarted, 1) != 0)
        {
            return new ValueTask(disposeCompletion.Task);
        }

        return new ValueTask(DisposeCoreAsync());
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
