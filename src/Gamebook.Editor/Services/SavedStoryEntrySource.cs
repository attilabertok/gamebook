using System.Collections.Immutable;
using Gamebook.Application.Reading;
using Gamebook.Domain;
using Gamebook.Domain.Errors;
using Gamebook.Domain.Foundation;
using Gamebook.Domain.Ids;

namespace Gamebook.Editor.Services;

public sealed class SavedStoryEntrySource(IEnumerable<Entry> entries) : IEntrySource
{
    private readonly ImmutableDictionary<EntryId, Entry> entries = entries.ToImmutableDictionary(entry => entry.Id);

    public bool Contains(EntryId id) => entries.ContainsKey(id);

    public Task<Result<Entry, ReaderError>> LoadEntry(EntryId id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(entries.TryGetValue(id, out var entry)
            ? Result<Entry, ReaderError>.Success(entry)
            : Result<Entry, ReaderError>.Failure(new EntryNotFound(id)));
    }

    public Task<Result<ImmutableArray<EntryId>, ReaderError>> GetEntryIds(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(Result<ImmutableArray<EntryId>, ReaderError>.Success([.. entries.Keys]));
    }
}
