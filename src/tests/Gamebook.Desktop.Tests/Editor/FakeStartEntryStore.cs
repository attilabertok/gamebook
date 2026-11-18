using Gamebook.Application;
using Gamebook.Domain.Errors;
using Gamebook.Domain.Foundation;
using Gamebook.Domain.Ids;

namespace Gamebook.Desktop.Tests.Editor;

internal sealed class FakeStartEntryStore : IGamebookStartEntryStore
{
    public Task<Result<Option<EntryId>, ReaderError>> LoadStartEntry(CancellationToken ct) =>
        Task.FromResult(Result<Option<EntryId>, ReaderError>.Success(Option<EntryId>.None()));

    public Task<Result<Option<EntryId>, ReaderError>> SaveStartEntry(Option<EntryId> startEntryId, CancellationToken ct) =>
        Task.FromResult(Result<Option<EntryId>, ReaderError>.Success(startEntryId));
}
