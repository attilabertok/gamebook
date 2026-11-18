using System.Collections.Immutable;
using Gamebook.Domain.Foundation;
using Gamebook.Domain.Ids;

namespace Gamebook.Editor.Services;

public sealed record EditorHistory(ImmutableArray<EntryId> Entries, int Position)
{
    public static EditorHistory Empty { get; } = new([], -1);

    public bool CanGoBack => Position > 0;

    public bool CanGoForward => Position >= 0 && Position < Entries.Length - 1;

    public EditorHistory Record(EntryId id) => IsCurrentEntry(id)
        ? this
        : new([.. Entries.Take(Position + 1), id], Position + 1);

    public EditorHistory RecordTransition(Option<EntryId> source, EntryId target) =>
        source.Match(Record, () => this).Record(target);

    public EditorHistory At(int position) => position >= 0 && position < Entries.Length
        ? this with { Position = position }
        : this;

    private bool IsCurrentEntry(EntryId id) => Position >= 0 && Position < Entries.Length && Entries[Position] == id;
}
