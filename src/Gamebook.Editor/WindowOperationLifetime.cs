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
    private readonly object _gate = new();
    private readonly CancellationTokenSource _shutdownCancellation = new();
    private TaskCompletionSource? _shutdownCompletion;
    private int _activeOperations;
    private bool _shutdownRequested;

    public CancellationToken OperationCancellationToken => _shutdownCancellation.Token;

    public bool IsShutdownRequested
    {
        get
        {
            lock (_gate)
            {
                return _shutdownRequested;
            }
        }
    }

    public Task TrackAsync(Func<CancellationToken, Task> operation)
    {
        ArgumentNullException.ThrowIfNull(operation);

        CancellationToken cancellationToken;

        lock (_gate)
        {
            if (_shutdownRequested)
            {
                return Task.FromCanceled(_shutdownCancellation.Token);
            }

            _activeOperations++;
            cancellationToken = _shutdownCancellation.Token;
        }

        return RunTrackedAsync(operation, cancellationToken);
    }

    public Task ShutdownAsync()
    {
        lock (_gate)
        {
            if (!_shutdownRequested)
            {
                _shutdownRequested = true;
                _shutdownCancellation.Cancel();
            }

            if (_activeOperations == 0)
            {
                return Task.CompletedTask;
            }

            _shutdownCompletion ??= new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            return _shutdownCompletion.Task;
        }
    }

    public void Dispose() => _shutdownCancellation.Dispose();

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

        lock (_gate)
        {
            _activeOperations--;

            if (_shutdownRequested && _activeOperations == 0)
            {
                shutdownCompletion = _shutdownCompletion;
                _shutdownCompletion = null;
            }
        }

        shutdownCompletion?.TrySetResult();
    }
}

public sealed class EditorServiceProviderHost(object serviceProvider, IEditorWindowOperationLifetime windowLifetime) : IAsyncDisposable
{
    private readonly IDisposable _serviceProvider = serviceProvider as IDisposable
        ?? throw new ArgumentException("The service provider must implement IDisposable.", nameof(serviceProvider));
    private readonly IAsyncDisposable? _asyncServiceProvider = serviceProvider as IAsyncDisposable;
    private readonly IEditorWindowOperationLifetime _windowLifetime =
        windowLifetime ?? throw new ArgumentNullException(nameof(windowLifetime));
    private readonly TaskCompletionSource _disposeCompletion = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _disposeStarted;

    public ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposeStarted, 1) != 0)
        {
            return new ValueTask(_disposeCompletion.Task);
        }

        return new ValueTask(DisposeCoreAsync());
    }

    private async Task DisposeCoreAsync()
    {
        try
        {
            await _windowLifetime.ShutdownAsync();
            if (_asyncServiceProvider is not null)
            {
                await _asyncServiceProvider.DisposeAsync();
            }
            else
            {
                _serviceProvider.Dispose();
            }
        }
        finally
        {
            _disposeCompletion.TrySetResult();
        }
    }
}
