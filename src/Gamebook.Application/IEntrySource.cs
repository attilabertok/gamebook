using Gamebook.Domain.Errors;
using Gamebook.Domain.Foundation;
using Gamebook.Domain.Ids;

namespace Gamebook.Application;

public interface IEntrySource
{
    Task<Result<Entry, ReaderError>> LoadEntry(EntryId id, CancellationToken ct);

    Task<Result<ImmutableArray<EntryId>, ReaderError>> GetEntryIds(CancellationToken ct);
}
