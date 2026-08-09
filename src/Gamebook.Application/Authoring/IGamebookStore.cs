using System.Collections.Immutable;
using Gamebook.Domain;

namespace Gamebook.Application.Authoring;

public interface IGamebookStore
{
    Task<Result<Entry, EditorError>> LoadEntry(EntryId id, CancellationToken ct);

    Task<Result<ImmutableArray<EntryId>, EditorError>> GetEntryIds(CancellationToken ct);

    Task<Result<Unit, EditorError>> SaveEntry(Entry entry, CancellationToken ct);

    Task<Result<Unit, EditorError>> DeleteEntry(EntryId id, CancellationToken ct);

    Task<Result<bool, EditorError>> EntryExists(EntryId id, CancellationToken ct);

    Task<Result<ImmutableArray<EntryReference>, EditorError>> GetInboundReferences(
        EntryId id,
        CancellationToken ct);

    Task<Result<ImmutableArray<Entry>, EditorError>> LoadEntries(CancellationToken ct);
}
