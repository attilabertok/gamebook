namespace Gamebook.UI.Windowing;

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

    private async Task RunTrackedAsync(Func<CancellationToken, Task> operation, CancellationToken cancellationToken = default)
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
