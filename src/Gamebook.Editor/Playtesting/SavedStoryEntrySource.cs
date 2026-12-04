using System.Collections.Immutable;
using Gamebook.Application.Reading;
using Gamebook.Domain.Entries;
using Gamebook.Domain.Errors;
using Gamebook.Domain.Foundation;

namespace Gamebook.Editor.Playtesting;

public sealed class SavedStoryEntrySource(IEnumerable<Entry> entries) : IEntrySource
{
    private readonly ImmutableDictionary<EntryId, Entry> entries = entries.ToImmutableDictionary(entry => entry.Id);

    public bool Contains(EntryId id) => entries.ContainsKey(id);

    public Task<Result<Entry, ReaderErrorBase>> LoadEntry(EntryId id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(entries.TryGetValue(id, out var entry)
            ? Result<Entry, ReaderErrorBase>.Success(entry)
            : Result<Entry, ReaderErrorBase>.Failure(new EntryNotFound(id)));
    }

    public Task<Result<ImmutableArray<EntryId>, ReaderErrorBase>> GetEntryIds(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(Result<ImmutableArray<EntryId>, ReaderErrorBase>.Success([.. entries.Keys]));
    }
}
