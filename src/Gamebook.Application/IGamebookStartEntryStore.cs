using Gamebook.Domain;

namespace Gamebook.Application;

public interface IGamebookStartEntryStore
{
    Task<Result<Option<EntryId>, ReaderError>> LoadStartEntry(CancellationToken ct);

    Task<Result<Option<EntryId>, ReaderError>> SaveStartEntry(Option<EntryId> startEntryId, CancellationToken ct);
}
