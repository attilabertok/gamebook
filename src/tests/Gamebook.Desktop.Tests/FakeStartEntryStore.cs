using Gamebook.Application;
using Gamebook.Domain.Errors;
using Gamebook.Domain.Foundation;
using Gamebook.Domain.Ids;

namespace Gamebook.Desktop.Tests;

internal sealed class FakeStartEntryStore(
    Option<EntryId> persistedStart,
    List<string>? events = null,
    bool cancelSaveWhenTokenIsCancelled = false) : IGamebookStartEntryStore
{
    private readonly List<string> events = events ?? [];
    private Option<EntryId> persistedStart = persistedStart;

    public List<EntryId> SavedStarts { get; } = [];

    public EntryId? CurrentPersistedStart => persistedStart.Match<EntryId?>(
        onSome: static entryId => entryId,
        onNone: static () => null);

    public void SetPersistedStart(EntryId entryId) => persistedStart = Option<EntryId>.Some(entryId);

    public Task<Result<Option<EntryId>, ReaderError>> LoadStartEntry(CancellationToken ct) =>
        Task.FromResult(Result<Option<EntryId>, ReaderError>.Success(persistedStart));

    public Task<Result<Option<EntryId>, ReaderError>> SaveStartEntry(Option<EntryId> startEntryId, CancellationToken ct)
    {
        if (cancelSaveWhenTokenIsCancelled)
        {
            ct.ThrowIfCancellationRequested();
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

        return Task.FromResult(Result<Option<EntryId>, ReaderError>.Success(startEntryId));
    }
}
