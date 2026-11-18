namespace Gamebook.Application;

public sealed class SessionRootSwitchCoordinator<TRoot>(TRoot activeRoot)
    where TRoot : notnull
{
    private readonly Lock gate = new();
    private readonly SemaphoreSlim switchGate = new(1, 1);
    private TRoot activeRoot = activeRoot;

    public TRoot ActiveRoot
    {
        get
        {
            lock (gate)
            {
                return activeRoot;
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

        await switchGate.WaitAsync(ct);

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

            lock (gate)
            {
                activeRoot = candidate;
            }

            candidateCreated = false;
        }
        catch
        {
            if (!candidateCreated)
            {
                throw;
            }

            try
            {
                await disposeCandidateAsync(candidate!);
            }
            catch
            {
                // Preserve the switching failure when candidate cleanup also fails.
            }

            throw;
        }
        finally
        {
            switchGate.Release();
        }
    }
}
