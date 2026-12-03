using System.Collections.Immutable;
using Gamebook.Domain.Foundation;

namespace Gamebook.Editor.Navigation;

public sealed record EditorHistory<T>(ImmutableArray<T> Entries, int Position)
{
    public static EditorHistory<T> Empty { get; } = new([], -1);

    public bool CanGoBack => Position > 0;

    public bool CanGoForward => Position >= 0 && Position < Entries.Length - 1;

    public EditorHistory<T> Record(T id) => IsCurrentEntry(id)
        ? this
        : new([.. Entries.Take(Position + 1), id], Position + 1);

    public EditorHistory<T> RecordTransition(Option<T> source, T target) =>
        source.Match(Record, () => this).Record(target);

    public EditorHistory<T> At(int position) => position >= 0 && position < Entries.Length
        ? this with { Position = position }
        : this;

    public EditorHistory<T> Retain(Func<T, bool> isAvailable)
    {
        var available = Entries.Select((item, index) => (Item: item, Index: index)).Where(visit => isAvailable(visit.Item)).ToArray();
        if (available.Length == Entries.Length)
        {
            return this;
        }

        if (available.Length == 0)
        {
            return Empty;
        }

        var visits = available.Where((visit, i) => i == 0 || !EqualityComparer<T>.Default.Equals(visit.Item, available[i - 1].Item)).ToArray();
        var position = Math.Max(0, Array.FindLastIndex(visits, visit => visit.Index <= Position));
        return new([.. visits.Select(visit => visit.Item)], position);
    }

    private bool IsCurrentEntry(T id) =>
        Position >= 0 && Position < Entries.Length && EqualityComparer<T>.Default.Equals(Entries[Position], id);
}
