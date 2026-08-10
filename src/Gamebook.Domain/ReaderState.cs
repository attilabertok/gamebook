using System.Collections.Immutable;

namespace Gamebook.Domain;

public sealed record ReaderState
{
    public ReaderState(
        ReadingFrame current,
        ImmutableStack<ReadingFrame> back,
        ImmutableStack<ReadingFrame> forward)
        : this(current, back, forward, null)
    {
    }

    internal ReaderState(
        ReadingFrame current,
        ImmutableStack<ReadingFrame> back,
        ImmutableStack<ReadingFrame> forward,
        PendingReaderLoad? pendingLoad)
    {
        Current = current;
        Back = back;
        Forward = forward;
        this.PendingLoad = pendingLoad;
    }

    public static ReaderState Empty { get; } = new(
        ReadingFrame.Empty,
        ImmutableStack<ReadingFrame>.Empty,
        ImmutableStack<ReadingFrame>.Empty);

    public ReadingFrame Current
    {
        get;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            field = value;
        }
    } = null!;

    public ImmutableStack<ReadingFrame> Back
    {
        get;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            field = value;
        }
    } = null!;

    public ImmutableStack<ReadingFrame> Forward
    {
        get;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            field = value;
        }
    } = null!;

    public bool IsLoading => PendingLoad is not null;

    public bool CanGoBack => !Back.IsEmpty;

    public bool CanGoForward => !Forward.IsEmpty;

    internal PendingReaderLoad? PendingLoad { get; }

    internal ReaderState WithPending(PendingReaderLoad? pendingLoad) =>
        new(Current, Back, Forward, pendingLoad);

    public bool Equals(ReaderState? other)
    {
        return ReferenceEquals(this, other)
            || (other is not null
                && Current == other.Current
                && PendingLoad == other.PendingLoad
                && Back.SequenceEqual(other.Back)
                && Forward.SequenceEqual(other.Forward));
    }

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Current);
        hash.Add(PendingLoad);
        AddHistoryToHash(ref hash, Back);
        AddHistoryToHash(ref hash, Forward);
        return hash.ToHashCode();
    }

    private static void AddHistoryToHash(ref HashCode hash, ImmutableStack<ReadingFrame> history)
    {
        hash.Add(history.Count());

        foreach (var frame in history)
        {
            hash.Add(frame);
        }
    }
}

internal abstract record PendingReaderLoad(EntryId Target);

internal sealed record StartPendingReaderLoad(EntryId Target) : PendingReaderLoad(Target);

internal sealed record FollowPendingReaderLoad(EntryId Target) : PendingReaderLoad(Target);

internal sealed record RestartPendingReaderLoad(EntryId Target) : PendingReaderLoad(Target);
