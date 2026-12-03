using Gamebook.Application.Reading;
using Gamebook.Domain.Errors;
using Gamebook.Domain.Foundation;
using Gamebook.Domain.Ids;

namespace Gamebook.Desktop.Reading.DesignTime;

internal sealed class DesignTimeEntrySource : IEntrySource
{
    public Task<Result<ImmutableArray<EntryId>, ReaderError>> GetEntryIds(CancellationToken cancellationToken = default) =>
        Task.FromResult(Result<ImmutableArray<EntryId>, ReaderError>.Success(ImmutableArray<EntryId>.Empty));

    public Task<Result<Entry, ReaderError>> LoadEntry(EntryId id, CancellationToken cancellationToken = default) =>
        Task.FromResult(Result<Entry, ReaderError>.Failure(new EntryNotFound(id)));
}
