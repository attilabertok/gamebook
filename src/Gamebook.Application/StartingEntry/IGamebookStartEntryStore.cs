using Gamebook.Domain.Entries;
using Gamebook.Domain.Errors;
using Gamebook.Domain.Foundation;

namespace Gamebook.Application.StartingEntry;

public interface IGamebookStartEntryStore
{
    Task<Result<Option<EntryId>, ReaderError>> LoadStartEntry(CancellationToken cancellationToken = default);

    Task<Result<Option<EntryId>, ReaderError>> SaveStartEntry(Option<EntryId> startEntryId, CancellationToken cancellationToken = default);
}
