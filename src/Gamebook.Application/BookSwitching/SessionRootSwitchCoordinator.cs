namespace Gamebook.Application.BookSwitching;

public sealed class SessionRootSwitchCoordinator<TRoot>(TRoot activeRoot, ISessionRootLifecycle<TRoot> lifecycle)
    where TRoot : notnull
{
    private readonly ISessionRootLifecycle<TRoot> lifecycle = lifecycle ?? throw new ArgumentNullException(nameof(lifecycle));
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
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(createCandidateAsync);

        await switchGate.WaitAsync(cancellationToken);

        var candidateCreated = false;
        TRoot? candidate = default;

        try
        {
            candidate = await createCandidateAsync(cancellationToken);
            candidateCreated = true;
            cancellationToken.ThrowIfCancellationRequested();

            await lifecycle.PrepareAsync(candidate, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();

            await lifecycle.QuiesceAsync(ActiveRoot);
            await lifecycle.PromoteAsync(candidate);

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
                await lifecycle.DisposeCandidateAsync(candidate!);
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
