namespace Gamebook.UI.Windowing;

public interface IWindowOperationLifetime
{
    CancellationToken OperationCancellationToken { get; }

    bool IsShutdownRequested { get; }

    Task TrackAsync(Func<CancellationToken, Task> operation);

    Task ShutdownAsync();
}
