using System.Collections.Immutable;
using System.Runtime.ExceptionServices;
using Gamebook.Application.Reading;
using Gamebook.Domain.Entries;
using Gamebook.Domain.Errors;
using Gamebook.Domain.Foundation;

namespace Gamebook.Application.Testing.Common;

public sealed class FakeEntrySource : IEntrySource
{
    private readonly Dictionary<EntryId, Result<Entry, ReaderErrorBase>> entries = [];
    private readonly HashSet<EntryId> cancellableEntries = [];
    private readonly Dictionary<EntryId, Exception> thrownExceptions = [];
    private readonly Dictionary<EntryId, DelayedLoad> delayedLoads = [];
    private readonly Dictionary<EntryId, Action> afterSuccessfulLoads = [];

    public List<EntryId> LoadedIds { get; } = [];

    public List<CancellationToken> LoadCancellationTokens { get; } = [];

    public FakeEntrySource WithEntry(Entry entry)
    {
        entries[entry.Id] = Result<Entry, ReaderErrorBase>.Success(entry);
        return this;
    }

    public FakeEntrySource WithFailure(EntryId id, ReaderErrorBase error)
    {
        entries[id] = Result<Entry, ReaderErrorBase>.Failure(error);
        return this;
    }

    public FakeEntrySource WithCancellableEntry(Entry entry)
    {
        entries[entry.Id] = Result<Entry, ReaderErrorBase>.Success(entry);
        cancellableEntries.Add(entry.Id);
        return this;
    }

    public FakeEntrySource WithThrownException(EntryId id, Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        thrownExceptions[id] = exception;
        return this;
    }

    public FakeEntrySource WithDelayedEntry(Entry entry)
    {
        entries[entry.Id] = Result<Entry, ReaderErrorBase>.Success(entry);
        delayedLoads[entry.Id] = new DelayedLoad();
        return this;
    }

    public FakeEntrySource WithCancellationRequestedAfterSuccessfulLoad(
        EntryId id,
        CancellationTokenSource cancellation)
    {
        ArgumentNullException.ThrowIfNull(cancellation);
        afterSuccessfulLoads[id] = cancellation.Cancel;
        return this;
    }

    public Task WaitForDelayedLoadToStartAsync(EntryId id, CancellationToken cancellationToken = default) =>
        delayedLoads[id].Started.Task.WaitAsync(cancellationToken);

    public void ReleaseDelayedEntry(EntryId id) =>
        delayedLoads[id].Release.TrySetResult();

    public async Task<Result<Entry, ReaderErrorBase>> LoadEntry(EntryId id, CancellationToken cancellationToken = default)
    {
        LoadedIds.Add(id);
        LoadCancellationTokens.Add(cancellationToken);

        if (thrownExceptions.TryGetValue(id, out var exception))
        {
            ExceptionDispatchInfo.Capture(exception).Throw();
        }

        if (delayedLoads.TryGetValue(id, out var delayedLoad))
        {
            delayedLoad.Started.TrySetResult();
            await delayedLoad.Release.Task.WaitAsync(cancellationToken);
        }

        if (cancellableEntries.Contains(id))
        {
            cancellationToken.ThrowIfCancellationRequested();
        }

        var loadResult =
            entries.TryGetValue(id, out var result)
                ? result
                : Result<Entry, ReaderErrorBase>.Failure(new EntryNotFound(id));

        loadResult.Match(
            _ =>
            {
                if (afterSuccessfulLoads.TryGetValue(id, out var onSuccess))
                {
                    onSuccess();
                }

                return 0;
            },
            _ => 0);

        return loadResult;
    }

    public Task<Result<ImmutableArray<EntryId>, ReaderErrorBase>> GetEntryIds(CancellationToken cancellationToken = default) =>
        Task.FromResult(Result<ImmutableArray<EntryId>, ReaderErrorBase>.Success(ImmutableArray<EntryId>.Empty));

    private sealed class DelayedLoad
    {
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}
