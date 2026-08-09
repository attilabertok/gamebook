using System.Collections.Immutable;

namespace Gamebook.Domain;

public sealed record ReaderState
{
    private ReadingFrame _current = null!;
    private ImmutableStack<ReadingFrame> _back = null!;
    private ImmutableStack<ReadingFrame> _forward = null!;
    private readonly PendingReaderLoad? _pendingLoad;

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
        _pendingLoad = pendingLoad;
    }

    public static ReaderState Empty { get; } = new(
        ReadingFrame.Empty,
        ImmutableStack<ReadingFrame>.Empty,
        ImmutableStack<ReadingFrame>.Empty);

    public ReadingFrame Current
    {
        get => _current;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            _current = value;
        }
    }

    public ImmutableStack<ReadingFrame> Back
    {
        get => _back;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            _back = value;
        }
    }

    public ImmutableStack<ReadingFrame> Forward
    {
        get => _forward;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            _forward = value;
        }
    }

    public bool IsLoading => _pendingLoad is not null;

    public bool CanGoBack => !Back.IsEmpty;

    public bool CanGoForward => !Forward.IsEmpty;

    internal PendingReaderLoad? PendingLoad => _pendingLoad;

    internal ReaderState WithPending(PendingReaderLoad? pendingLoad) =>
        new(Current, Back, Forward, pendingLoad);

    public bool Equals(ReaderState? other)
    {
        return ReferenceEquals(this, other)
            || other is not null
            && Current == other.Current
            && _pendingLoad == other._pendingLoad
            && Back.SequenceEqual(other.Back)
            && Forward.SequenceEqual(other.Forward);
    }

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Current);
        hash.Add(_pendingLoad);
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
