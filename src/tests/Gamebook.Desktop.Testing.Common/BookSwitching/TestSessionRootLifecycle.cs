using Gamebook.Application.BookSwitching;

namespace Gamebook.Desktop.Testing.Common.BookSwitching;

internal sealed class TestSessionRootLifecycle<TRoot>(
    Func<TRoot, CancellationToken, Task> prepare,
    Func<TRoot, Task> quiesce,
    Func<TRoot, Task> promote,
    Func<TRoot, ValueTask> disposeCandidate) : ISessionRootLifecycle<TRoot>
{
    public Task PrepareAsync(TRoot candidate, CancellationToken cancellationToken = default) => prepare(candidate, cancellationToken);

    public Task QuiesceAsync(TRoot activeRoot) => quiesce(activeRoot);

    public Task PromoteAsync(TRoot candidate) => promote(candidate);

    public ValueTask DisposeCandidateAsync(TRoot candidate) => disposeCandidate(candidate);
}
