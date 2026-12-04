using Gamebook.Application.StartingEntry;
using Gamebook.Domain.Entries;
using Gamebook.Domain.Errors;
using Gamebook.Domain.Foundation;

namespace Gamebook.Desktop.Testing.Common.Editor.StartingEntry;

internal sealed class FakeStartEntryStore : IGamebookStartEntryStore
{
    public Task<Result<Option<EntryId>, ReaderErrorBase>> LoadStartEntry(CancellationToken cancellationToken = default) =>
        Task.FromResult(Result<Option<EntryId>, ReaderErrorBase>.Success(Option<EntryId>.None()));

    public Task<Result<Option<EntryId>, ReaderErrorBase>> SaveStartEntry(Option<EntryId> startEntryId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Result<Option<EntryId>, ReaderErrorBase>.Success(startEntryId));
}
