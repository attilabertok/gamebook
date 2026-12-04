using Gamebook.Application.StartingEntry;
using Gamebook.Domain.Entries;
using Gamebook.Domain.Errors;
using Gamebook.Domain.Foundation;

namespace Gamebook.Desktop.Testing.Common.Editor.StartingEntry;

internal sealed class TrackingStartEntryStore : IGamebookStartEntryStore
{
    private Option<EntryId> configuredStart = Option<EntryId>.None();

    public List<EntryId> SavedStarts { get; } = [];

    public Task<Result<Option<EntryId>, ReaderErrorBase>> LoadStartEntry(CancellationToken cancellationToken = default) =>
        Task.FromResult(Result<Option<EntryId>, ReaderErrorBase>.Success(configuredStart));

    public Task<Result<Option<EntryId>, ReaderErrorBase>> SaveStartEntry(
        Option<EntryId> startEntryId,
        CancellationToken cancellationToken = default)
    {
        configuredStart = startEntryId;
        _ = startEntryId.Match(
            onSome: entryId =>
            {
                SavedStarts.Add(entryId);
                return true;
            },
            onNone: static () => false);
        return Task.FromResult(Result<Option<EntryId>, ReaderErrorBase>.Success(startEntryId));
    }
}
