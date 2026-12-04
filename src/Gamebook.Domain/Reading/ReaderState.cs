using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using Gamebook.Domain.Foundation;
using Gamebook.Domain.Reading.Loads;

namespace Gamebook.Domain.Reading;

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
        PendingReaderLoadBase? pendingLoad)
    {
        Current = current;
        Back = back;
        Forward = forward;
        PendingLoad = pendingLoad;
    }

    public static ReaderState Empty { get; } = new(
        ReadingFrame.Empty,
        ImmutableStack<ReadingFrame>.Empty,
        ImmutableStack<ReadingFrame>.Empty);

    [SuppressMessage(WarningSuppression.Category, WarningSuppression.Rule.Sa1513, Justification = WarningSuppression.Reason)]
    [SuppressMessage(WarningSuppression.Category, WarningSuppression.Rule.Sa1500, Justification = WarningSuppression.Reason)]
    public ReadingFrame Current
    {
        get;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            field = value;
        }
    } = null!;

    [SuppressMessage(WarningSuppression.Category, WarningSuppression.Rule.Sa1513, Justification = WarningSuppression.Reason)]
    [SuppressMessage(WarningSuppression.Category, WarningSuppression.Rule.Sa1500, Justification = WarningSuppression.Reason)]
    public ImmutableStack<ReadingFrame> Back
    {
        get;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            field = value;
        }
    } = null!;

    [SuppressMessage(WarningSuppression.Category, WarningSuppression.Rule.Sa1513, Justification = WarningSuppression.Reason)]
    [SuppressMessage(WarningSuppression.Category, WarningSuppression.Rule.Sa1500, Justification = WarningSuppression.Reason)]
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

    internal PendingReaderLoadBase? PendingLoad { get; }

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
        HashCode hash = default;
        hash.Add(Current);
        hash.Add(PendingLoad);
        AddHistoryToHash(ref hash, Back);
        AddHistoryToHash(ref hash, Forward);
        return hash.ToHashCode();
    }

    internal ReaderState WithPending(PendingReaderLoadBase? pendingLoad) =>
        new(Current, Back, Forward, pendingLoad);

    private static void AddHistoryToHash(ref HashCode hash, ImmutableStack<ReadingFrame> history)
    {
        hash.Add(history.Count());

        foreach (var frame in history)
        {
            hash.Add(frame);
        }
    }
}
