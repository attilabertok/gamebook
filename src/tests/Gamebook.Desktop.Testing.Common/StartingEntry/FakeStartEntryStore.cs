using Gamebook.Application.StartingEntry;
using Gamebook.Domain.Entries;
using Gamebook.Domain.Errors;
using Gamebook.Domain.Foundation;

namespace Gamebook.Desktop.Testing.Common.StartingEntry;

internal sealed class FakeStartEntryStore(
    Option<EntryId> persistedStart,
    List<string>? events = null,
    SaveCancellationPolicy cancellationPolicy = SaveCancellationPolicy.IgnoreCancellation) : IGamebookStartEntryStore
{
    private readonly List<string> events = events ?? [];
    private Option<EntryId> persistedStart = persistedStart;

    public List<EntryId> SavedStarts { get; } = [];

    public EntryId? CurrentPersistedStart => persistedStart.Match<EntryId?>(
        onSome: static entryId => entryId,
        onNone: static () => null);

    public void SetPersistedStart(EntryId entryId) => persistedStart = Option<EntryId>.Some(entryId);

    public Task<Result<Option<EntryId>, ReaderErrorBase>> LoadStartEntry(CancellationToken cancellationToken = default) =>
        Task.FromResult(Result<Option<EntryId>, ReaderErrorBase>.Success(persistedStart));

    public Task<Result<Option<EntryId>, ReaderErrorBase>> SaveStartEntry(Option<EntryId> startEntryId, CancellationToken cancellationToken = default)
    {
        if (cancellationPolicy == SaveCancellationPolicy.ObserveCancellation)
        {
            cancellationToken.ThrowIfCancellationRequested();
        }

        persistedStart = startEntryId;

        startEntryId.Match(
            onSome: entryId =>
            {
                SavedStarts.Add(entryId);
                events.Add($"save:{entryId.Code.Value}");
                return 0;
            },
            onNone: () => 0);

        return Task.FromResult(Result<Option<EntryId>, ReaderErrorBase>.Success(startEntryId));
    }
}
