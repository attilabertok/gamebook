using Gamebook.Domain.Entries;
using Gamebook.Domain.Errors;
using Gamebook.Domain.Foundation;

namespace Gamebook.Application.Reading;

public interface IEntrySource
{
    Task<Result<Entry, ReaderError>> LoadEntry(EntryId id, CancellationToken cancellationToken = default);

    Task<Result<ImmutableArray<EntryId>, ReaderError>> GetEntryIds(CancellationToken cancellationToken = default);
}
