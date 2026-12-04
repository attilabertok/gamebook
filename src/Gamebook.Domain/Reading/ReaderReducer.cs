using System.Collections.Immutable;
using Gamebook.Domain.Entries;
using Gamebook.Domain.Errors;
using Gamebook.Domain.Foundation;
using Gamebook.Domain.Reading.Effects;
using Gamebook.Domain.Reading.Loads;
using Gamebook.Domain.Reading.Messages;

namespace Gamebook.Domain.Reading;

public static class ReaderReducer
{
    public static (ReaderState State, Option<ReaderEffectBase> Effect) Update(
        ReaderState state,
        ReaderMessageBase message)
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
            _ => throw new ArgumentOutOfRangeException(nameof(message), message, "Unknown reader message."),
        };
    }

    private static (ReaderState State, Option<ReaderEffectBase> Effect) BeginLoad(
        ReaderState state,
        PendingReaderLoadBase pendingLoad)
    {
        return state.IsLoading
            ? NoEffect(state)
            : (state.WithPending(pendingLoad), Option<ReaderEffectBase>.Some(new LoadEntry(pendingLoad.Target)));
    }

    private static (ReaderState State, Option<ReaderEffectBase> Effect) BeginFollow(
        ReaderState state,
        EntryId target)
    {
        return state.IsLoading || state.Current.Trail.IsEmpty || !CanFollowTo(state.Current, target)
            ? NoEffect(state)
            : BeginLoad(state, new FollowPendingReaderLoad(target));
    }

    private static (ReaderState State, Option<ReaderEffectBase> Effect) BeginRestart(ReaderState state)
    {
        return state.IsLoading || state.Current.Trail.IsEmpty
            ? NoEffect(state)
            : BeginLoad(state, new RestartPendingReaderLoad(state.Current.Trail[0].Id));
    }

    private static (ReaderState State, Option<ReaderEffectBase> Effect) CompleteLoad(
        ReaderState state,
        Result<Entry, ReaderErrorBase> result)
    {
        return state.PendingLoad is not { } pendingLoad
            ? NoEffect(state)
            : result.Match(
                entry => ApplyLoadedEntry(state, pendingLoad, entry),
                _ => NoEffect(state.WithPending(null)));
    }

    private static (ReaderState State, Option<ReaderEffectBase> Effect) ApplyLoadedEntry(
        ReaderState state,
        PendingReaderLoadBase pendingLoad,
        Entry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);

        var nextState = pendingLoad switch
        {
            StartPendingReaderLoad => CreateLoadedState(entry),
            FollowPendingReaderLoad follow => new ReaderState(
                state.Current.Append(entry, state.Current.CurrentChoices.First(choice => choice.Target == follow.Target)),
                state.Back.Push(state.Current),
                ImmutableStack<ReadingFrame>.Empty),
            RestartPendingReaderLoad => CreateLoadedState(entry),
            _ => throw new ArgumentOutOfRangeException(nameof(pendingLoad), pendingLoad, "Unknown pending load."),
        };

        return NoEffect(nextState);
    }

    private static ReaderState CreateLoadedState(Entry entry) =>
        new(
            new ReadingFrame([entry]),
            ImmutableStack<ReadingFrame>.Empty,
            ImmutableStack<ReadingFrame>.Empty);

    private static (ReaderState State, Option<ReaderEffectBase> Effect) MoveBack(ReaderState state)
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

    private static (ReaderState State, Option<ReaderEffectBase> Effect) MoveForward(ReaderState state)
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

    private static (ReaderState State, Option<ReaderEffectBase> Effect) NoEffect(ReaderState state) =>
        (State: state, Option<ReaderEffectBase>.None());

    private static bool CanFollowTo(ReadingFrame current, EntryId target) =>
        current.CurrentChoices.Any(choice => choice.Target == target);
}
