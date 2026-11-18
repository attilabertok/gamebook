using System.Collections.Immutable;
using Gamebook.Domain;
using Gamebook.Domain.Foundation;

namespace Gamebook.Desktop.Services;

internal sealed record ReaderViewportHistory
{
    private readonly ImmutableDictionary<ReadingFrame, ReaderViewportSnapshot> snapshots;

    private ReaderViewportHistory(ImmutableDictionary<ReadingFrame, ReaderViewportSnapshot> snapshots)
    {
        this.snapshots = snapshots;
    }

    public static ReaderViewportHistory Empty { get; } = new(ImmutableDictionary<ReadingFrame, ReaderViewportSnapshot>.Empty);

    public int Count => snapshots.Count;

    public ReaderViewportHistory Remember(ReadingFrame frame, ReaderViewportSnapshot snapshot) =>
        new(snapshots.SetItem(frame, snapshot));

    public Option<ReaderViewportSnapshot> Find(ReadingFrame frame) =>
        snapshots.TryGetValue(frame, out var snapshot)
            ? Option<ReaderViewportSnapshot>.Some(snapshot)
            : Option<ReaderViewportSnapshot>.None();

    public ReaderViewportHistory Prune(IEnumerable<ReadingFrame> reachableFrames)
    {
        var reachable = reachableFrames.ToImmutableHashSet();
        return new ReaderViewportHistory(snapshots.Where(pair => reachable.Contains(pair.Key)).ToImmutableDictionary());
    }
}
