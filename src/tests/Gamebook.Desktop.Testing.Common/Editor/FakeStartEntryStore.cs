using Gamebook.Application.StartingEntry;
using Gamebook.Domain.Errors;
using Gamebook.Domain.Foundation;
using Gamebook.Domain.Ids;

namespace Gamebook.Desktop.Testing.Common.Editor;

internal sealed class FakeStartEntryStore : IGamebookStartEntryStore
{
    public Task<Result<Option<EntryId>, ReaderError>> LoadStartEntry(CancellationToken cancellationToken = default) =>
        Task.FromResult(Result<Option<EntryId>, ReaderError>.Success(Option<EntryId>.None()));

    public Task<Result<Option<EntryId>, ReaderError>> SaveStartEntry(Option<EntryId> startEntryId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Result<Option<EntryId>, ReaderError>.Success(startEntryId));
}
