namespace Gamebook.Application;

public interface ISessionRootLifecycle<in TRoot>
{
    Task PrepareAsync(TRoot candidate, CancellationToken cancellationToken = default);

    Task QuiesceAsync(TRoot activeRoot);

    Task PromoteAsync(TRoot candidate);

    ValueTask DisposeCandidateAsync(TRoot candidate);
}
