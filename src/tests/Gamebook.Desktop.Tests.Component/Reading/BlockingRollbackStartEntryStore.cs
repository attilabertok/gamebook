using FluentAssertions;
using Gamebook.Application.StartingEntry;
using Gamebook.Domain.Entries;
using Gamebook.Domain.Errors;
using Gamebook.Domain.Foundation;

namespace Gamebook.Desktop.Tests.Component.Reading;

internal sealed class BlockingRollbackStartEntryStore(
    EntryId previousStart,
    FakeDisposableProvider provider,
    List<string> events) : IGamebookStartEntryStore
{
    private readonly TaskCompletionSource rollbackStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource rollbackRelease = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private Option<EntryId> persistedStart = Option<EntryId>.Some(previousStart);

    public EntryId? CurrentPersistedStart => persistedStart.Match<EntryId?>(
        onSome: static entryId => entryId,
        onNone: static () => null);

    public Task<Result<Option<EntryId>, ReaderErrorBase>> LoadStartEntry(CancellationToken cancellationToken = default) =>
        Task.FromResult(Result<Option<EntryId>, ReaderErrorBase>.Success(persistedStart));

    public async Task<Result<Option<EntryId>, ReaderErrorBase>> SaveStartEntry(Option<EntryId> startEntryId, CancellationToken cancellationToken = default)
    {
        var entryId = startEntryId.Match(
            onSome: static value => value,
            onNone: static () => throw new InvalidOperationException("This test expects a configured start entry."));

        if (entryId == previousStart)
        {
            events.Add($"save:{entryId.Code.Value}-start");
            provider.IsDisposed.Should().BeFalse();
            rollbackStarted.TrySetResult();
            await rollbackRelease.Task.WaitAsync(cancellationToken);
            persistedStart = startEntryId;
            events.Add($"save:{entryId.Code.Value}-complete");
            return Result<Option<EntryId>, ReaderErrorBase>.Success(startEntryId);
        }

        persistedStart = startEntryId;
        events.Add($"save:{entryId.Code.Value}");
        return Result<Option<EntryId>, ReaderErrorBase>.Success(startEntryId);
    }

    public Task WaitForRollbackToStartAsync(CancellationToken cancellationToken = default) => rollbackStarted.Task.WaitAsync(cancellationToken);

    public void ReleaseRollback() => rollbackRelease.TrySetResult();

    public void FailRollback(Exception failure) => rollbackRelease.TrySetException(failure);
}
