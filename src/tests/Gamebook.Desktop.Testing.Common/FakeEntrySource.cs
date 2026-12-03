using System.Collections.Immutable;
using Gamebook.Application.Reading;
using Gamebook.Domain;
using Gamebook.Domain.Errors;
using Gamebook.Domain.Foundation;
using Gamebook.Domain.Ids;

namespace Gamebook.Desktop.Testing.Common;

internal sealed class FakeEntrySource : IEntrySource
{
    private readonly Dictionary<EntryId, Entry> entries;
    private readonly List<string> events;
    private readonly Dictionary<EntryId, DelayedLoad> delayedLoads = [];
    private readonly Dictionary<EntryId, Action> afterSuccessfulLoads = [];

    public FakeEntrySource(params Entry[] entries)
        : this(entries, [])
    {
    }

    public FakeEntrySource(IEnumerable<Entry> entries, List<string> events)
    {
        this.entries = entries.ToDictionary(entry => entry.Id);
        this.events = events;
    }

    public FakeEntrySource(Entry first, Entry second, List<string> events)
        : this([first, second], events)
    {
    }

    public FakeEntrySource(Entry first, Entry second, Entry third)
        : this([first, second, third], [])
    {
    }

    public List<EntryId> LoadedIds { get; } = [];

    public FakeEntrySource WithDelayedEntry(EntryId entryId)
    {
        delayedLoads[entryId] = new DelayedLoad();
        return this;
    }

    public FakeEntrySource WithCancellationRequestedAfterSuccessfulLoad(
        EntryId entryId,
        CancellationTokenSource cancellation)
    {
        ArgumentNullException.ThrowIfNull(cancellation);
        afterSuccessfulLoads[entryId] = cancellation.Cancel;
        return this;
    }

    public Task WaitForDelayedLoadToStartAsync(EntryId entryId, CancellationToken cancellationToken = default) =>
        delayedLoads[entryId].Started.Task.WaitAsync(cancellationToken);

    public void ReleaseDelayedEntry(EntryId entryId) =>
        delayedLoads[entryId].Release.TrySetResult();

    public Task<Result<ImmutableArray<EntryId>, ReaderError>> GetEntryIds(CancellationToken cancellationToken = default) =>
        Task.FromResult(
            Result<ImmutableArray<EntryId>, ReaderError>.Success(
                [.. entries.Keys.OrderBy(id => id.Code.Value)]));

    public Task<Result<Entry, ReaderError>> LoadEntry(EntryId id, CancellationToken cancellationToken = default)
    {
        LoadedIds.Add(id);
        events.Add($"load:{id.Code.Value}");

        if (delayedLoads.TryGetValue(id, out var delayedLoad))
        {
            delayedLoad.Started.TrySetResult();
            return WaitForReleaseAsync(delayedLoad, id, cancellationToken);
        }

        return Task.FromResult(CreateLoadResult(id));
    }

    private async Task<Result<Entry, ReaderError>> WaitForReleaseAsync(DelayedLoad delayedLoad, EntryId id, CancellationToken cancellationToken = default)
    {
        await delayedLoad.Release.Task.WaitAsync(cancellationToken);

        return CreateLoadResult(id);
    }

    private Result<Entry, ReaderError> CreateLoadResult(EntryId id)
    {
        var loadResult = entries.TryGetValue(id, out var entry)
            ? Result<Entry, ReaderError>.Success(entry)
            : Result<Entry, ReaderError>.Failure(new EntryNotFound(id));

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

    private sealed class DelayedLoad
    {
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}
