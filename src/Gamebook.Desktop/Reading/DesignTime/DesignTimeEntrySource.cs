using Gamebook.Application.Reading;
using Gamebook.Domain.Entries;
using Gamebook.Domain.Errors;
using Gamebook.Domain.Foundation;

namespace Gamebook.Desktop.Reading.DesignTime;

internal sealed class DesignTimeEntrySource : IEntrySource
{
    public Task<Result<ImmutableArray<EntryId>, ReaderErrorBase>> GetEntryIds(CancellationToken cancellationToken = default) =>
        Task.FromResult(Result<ImmutableArray<EntryId>, ReaderErrorBase>.Success(ImmutableArray<EntryId>.Empty));

    public Task<Result<Entry, ReaderErrorBase>> LoadEntry(EntryId id, CancellationToken cancellationToken = default) =>
        Task.FromResult(Result<Entry, ReaderErrorBase>.Failure(new EntryNotFound(id)));
}
