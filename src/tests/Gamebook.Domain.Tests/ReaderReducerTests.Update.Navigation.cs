using FluentAssertions;
using Gamebook.Domain.Messages;
using Gamebook.Testing.Common;

namespace Gamebook.Domain.Tests;

public sealed partial class ReaderReducerTests
{
    public sealed class UpdateNavigation
    {
        [Fact]
        public void Should_ExtendTheTrailAndBackHistory_When_FollowingChoices()
        {
            var entryA = CreateEntry("A", ["A-1"], "B");
            var entryB = CreateEntry("B", ["B-1"], "C");
            var entryC = CreateEntry("C", ["C-1"], "D");

            var state = StartWith(entryA);
            state = FollowTo(state, entryB);
            state = FollowTo(state, entryC);

            state.Current.Should().HaveTrail("A", "B", "C");
            state.Back.Should().HaveTrails(["A", "B"], ["A"]);
            state.Forward.Should().BeEmpty();
            state.Current.Should().HaveChoices("Choose D");
        }

        [Fact]
        public void Should_RestoreThePreviousFrameAndKeepTheCurrentFrameInForwardHistory_When_GoingBack()
        {
            var entryA = CreateEntry("A", ["A-1"], "B");
            var entryB = CreateEntry("B", ["B-1"], "C");
            var entryC = CreateEntry("C", ["C-1"], "D");

            var state = StartWith(entryA);
            state = FollowTo(state, entryB);
            state = FollowTo(state, entryC);

            var update = ReaderReducer.Update(state, new GoBack());

            update.State.Current.Should().HaveTrail("A", "B");
            update.State.Back.Should().HaveTrails(["A"]);
            update.State.Forward.Should().HaveTrails(["A", "B", "C"]);
            AssertNoEffect(update.Effect);
        }

        [Fact]
        public void Should_RestoreTheNextFrame_When_GoingForward()
        {
            var entryA = CreateEntry("A", ["A-1"], "B");
            var entryB = CreateEntry("B", ["B-1"], "C");
            var entryC = CreateEntry("C", ["C-1"], "D");

            var state = StartWith(entryA);
            state = FollowTo(state, entryB);
            state = FollowTo(state, entryC);
            state = ReaderReducer.Update(state, new GoBack()).State;

            var update = ReaderReducer.Update(state, new GoForward());

            update.State.Current.Should().HaveTrail("A", "B", "C");
            update.State.Back.Should().HaveTrails(["A", "B"], ["A"]);
            update.State.Forward.Should().BeEmpty();
            AssertNoEffect(update.Effect);
        }

        [Fact]
        public void Should_ClearForwardHistory_When_FollowingAnotherChoiceAfterGoingBack()
        {
            var entryA = CreateEntry("A", ["A-1"], "B");
            var entryB = CreateEntry("B", ["B-1"], "C", "D");
            var entryC = CreateEntry("C", ["C-1"]);
            var entryD = CreateEntry("D", ["D-1"]);

            var state = StartWith(entryA);
            state = FollowTo(state, entryB);
            state = FollowTo(state, entryC);
            state = ReaderReducer.Update(state, new GoBack()).State;
            state = FollowTo(state, entryD);

            state.Current.Should().HaveTrail("A", "B", "D");
            state.Back.Should().HaveTrails(["A", "B"], ["A"]);
            state.Forward.Should().BeEmpty();
        }

        [Fact]
        public void Should_KeepTheCurrentFrameWithoutEffects_When_NavigatingEmptyHistory()
        {
            var entryA = CreateEntry("A", ["A-1"], "B");
            var state = StartWith(entryA);

            var back = ReaderReducer.Update(state, new GoBack());
            var forward = ReaderReducer.Update(back.State, new GoForward());

            back.State.Current.Should().HaveTrail("A");
            forward.State.Current.Should().HaveTrail("A");
            back.State.Back.Should().BeEmpty();
            back.State.Forward.Should().BeEmpty();
            forward.State.Back.Should().BeEmpty();
            forward.State.Forward.Should().BeEmpty();
            AssertNoEffect(back.Effect);
            AssertNoEffect(forward.Effect);
        }

        [Fact]
        public void Should_RestoreAnEqualStateAndHashCode_When_GoingBackThenForward()
        {
            var entryA = CreateEntry("A", ["A-1"], "B");
            var entryB = CreateEntry("B", ["B-1"], "C");
            var entryC = CreateEntry("C", ["C-1"]);

            var state = StartWith(entryA);
            state = FollowTo(state, entryB);
            state = FollowTo(state, entryC);

            var roundTripped = ReaderReducer.Update(
                ReaderReducer.Update(state, new GoBack()).State,
                new GoForward()).State;

            roundTripped.Should().NotBeSameAs(state);
            roundTripped.Should().Be(state);
            roundTripped.GetHashCode().Should().Be(state.GetHashCode());
        }
    }
}
