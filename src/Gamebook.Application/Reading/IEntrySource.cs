using Gamebook.Domain.Entries;
using Gamebook.Domain.Errors;
using Gamebook.Domain.Foundation;

namespace Gamebook.Application.Reading;

public interface IEntrySource
{
    Task<Result<Entry, ReaderErrorBase>> LoadEntry(EntryId id, CancellationToken cancellationToken = default);

    Task<Result<ImmutableArray<EntryId>, ReaderErrorBase>> GetEntryIds(CancellationToken cancellationToken = default);
}
