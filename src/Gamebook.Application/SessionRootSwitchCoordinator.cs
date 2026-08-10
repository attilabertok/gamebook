namespace Gamebook.Application;

public sealed class SessionRootSwitchCoordinator<TRoot>
    where TRoot : notnull
{
    private readonly object _gate = new();
    private readonly SemaphoreSlim _switchGate = new(1, 1);
    private TRoot _activeRoot;

    public SessionRootSwitchCoordinator(TRoot activeRoot)
    {
        _activeRoot = activeRoot;
    }

    public TRoot ActiveRoot
    {
        get
        {
            lock (_gate)
            {
                return _activeRoot;
            }
        }
    }

    public async Task SwitchAsync(
        Func<CancellationToken, Task<TRoot>> createCandidateAsync,
        Func<TRoot, CancellationToken, Task> prepareCandidateAsync,
        Func<TRoot, Task> quiesceActiveRootAsync,
        Func<TRoot, Task> promoteCandidateAsync,
        Func<TRoot, ValueTask> disposeCandidateAsync,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(createCandidateAsync);
        ArgumentNullException.ThrowIfNull(prepareCandidateAsync);
        ArgumentNullException.ThrowIfNull(quiesceActiveRootAsync);
        ArgumentNullException.ThrowIfNull(promoteCandidateAsync);
        ArgumentNullException.ThrowIfNull(disposeCandidateAsync);

        await _switchGate.WaitAsync(ct);

        var candidateCreated = false;
        TRoot? candidate = default;

        try
        {
            candidate = await createCandidateAsync(ct);
            candidateCreated = true;
            ct.ThrowIfCancellationRequested();

            await prepareCandidateAsync(candidate, ct);
            ct.ThrowIfCancellationRequested();

            await quiesceActiveRootAsync(ActiveRoot);
            await promoteCandidateAsync(candidate);

            lock (_gate)
            {
                _activeRoot = candidate;
            }

            candidateCreated = false;
        }
        catch
        {
            if (candidateCreated)
            {
                try
                {
                    await disposeCandidateAsync(candidate!);
                }
                catch
                {
                    // Preserve the switching failure when candidate cleanup also fails.
                }
            }

            throw;
        }
        finally
        {
            _switchGate.Release();
        }
    }

}
