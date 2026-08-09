using System.Collections.Immutable;

namespace Gamebook.Domain;

public static class ReaderReducer
{
    public static (ReaderState State, Option<ReaderEffect> Effect) Update(
        ReaderState state,
        ReaderMessage message)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(message);

        return message switch
        {
            StartReading start => BeginLoad(state, new StartPendingReaderLoad(start.InitialEntryId)),
            FollowEntry follow => BeginFollow(state, follow.Target),
            GoBack _ => MoveBack(state),
            GoForward _ => MoveForward(state),
            Restart => BeginRestart(state),
            EntryLoaded loaded => CompleteLoad(state, loaded.Result),
            _ => throw new ArgumentOutOfRangeException(nameof(message), message, "Unknown reader message.")
        };
    }

    private static (ReaderState State, Option<ReaderEffect> Effect) BeginLoad(
        ReaderState state,
        PendingReaderLoad pendingLoad)
    {
        if (state.IsLoading)
        {
            return NoEffect(state);
        }

        return (state.WithPending(pendingLoad), Option<ReaderEffect>.Some(new LoadEntry(pendingLoad.Target)));
    }

    private static (ReaderState State, Option<ReaderEffect> Effect) BeginFollow(
        ReaderState state,
        EntryId target)
    {
        if (state.IsLoading || state.Current.Trail.IsEmpty || !CanFollowTo(state.Current, target))
        {
            return NoEffect(state);
        }

        return BeginLoad(state, new FollowPendingReaderLoad(target));
    }

    private static (ReaderState State, Option<ReaderEffect> Effect) BeginRestart(ReaderState state)
    {
        if (state.IsLoading || state.Current.Trail.IsEmpty)
        {
            return NoEffect(state);
        }

        return BeginLoad(state, new RestartPendingReaderLoad(state.Current.Trail[0].Id));
    }

    private static (ReaderState State, Option<ReaderEffect> Effect) CompleteLoad(
        ReaderState state,
        Result<Entry, ReaderError> result)
    {
        if (state.PendingLoad is not { } pendingLoad)
        {
            return NoEffect(state);
        }

        return result.Match(
            entry => ApplyLoadedEntry(state, pendingLoad, entry),
            _ => NoEffect(state.WithPending(null)));
    }

    private static (ReaderState State, Option<ReaderEffect> Effect) ApplyLoadedEntry(
        ReaderState state,
        PendingReaderLoad pendingLoad,
        Entry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);

        var nextState = pendingLoad switch
        {
            StartPendingReaderLoad => CreateLoadedState(entry),
            FollowPendingReaderLoad => new ReaderState(
                state.Current.Append(entry),
                state.Back.Push(state.Current),
                ImmutableStack<ReadingFrame>.Empty),
            RestartPendingReaderLoad => CreateLoadedState(entry),
            _ => throw new ArgumentOutOfRangeException(nameof(pendingLoad), pendingLoad, "Unknown pending load.")
        };

        return NoEffect(nextState);
    }

    private static ReaderState CreateLoadedState(Entry entry) =>
        new(
            new ReadingFrame(ImmutableArray.Create(entry)),
            ImmutableStack<ReadingFrame>.Empty,
            ImmutableStack<ReadingFrame>.Empty);

    private static (ReaderState State, Option<ReaderEffect> Effect) MoveBack(ReaderState state)
    {
        if (state.IsLoading || state.Back.IsEmpty)
        {
            return NoEffect(state);
        }

        var previous = state.Back.Peek();
        var nextBack = state.Back.Pop();
        var nextForward = state.Forward.Push(state.Current);

        return NoEffect(new ReaderState(previous, nextBack, nextForward));
    }

    private static (ReaderState State, Option<ReaderEffect> Effect) MoveForward(ReaderState state)
    {
        if (state.IsLoading || state.Forward.IsEmpty)
        {
            return NoEffect(state);
        }

        var next = state.Forward.Peek();
        var nextForward = state.Forward.Pop();
        var nextBack = state.Back.Push(state.Current);

        return NoEffect(new ReaderState(next, nextBack, nextForward));
    }

    private static (ReaderState State, Option<ReaderEffect> Effect) NoEffect(ReaderState state) =>
        (state, Option<ReaderEffect>.None());

    private static bool CanFollowTo(ReadingFrame current, EntryId target) =>
        current.CurrentChoices.Any(choice => choice.Target == target);
}
