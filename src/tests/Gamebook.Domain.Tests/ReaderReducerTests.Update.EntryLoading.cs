using FluentAssertions;
using Gamebook.Domain.Errors;
using Gamebook.Domain.Foundation;
using Gamebook.Domain.Messages;
using GameBook.Testing.Common;

namespace Gamebook.Domain.Tests;

public sealed partial class ReaderReducerTests
{
    public sealed class UpdateEntryLoading
    {
        [Fact]
        public void Should_LoadTheStartingEntryIntoTheCurrentFrame()
        {
            var entryA = CreateEntry("A", ["A-1", "A-2"], "B");

            var started = ReaderReducer.Update(ReaderState.Empty, new StartReading(entryA.Id));

            started.State.IsLoading.Should().BeTrue();
            started.State.Current.Trail.Should().BeEmpty();
            started.State.CanGoBack.Should().BeFalse();
            started.State.CanGoForward.Should().BeFalse();
            AssertLoadEffect(started.Effect, entryA.Id);

            var completed = ReaderReducer.Update(
                started.State,
                new EntryLoaded(Result<Entry, ReaderError>.Success(entryA)));

            completed.State.IsLoading.Should().BeFalse();
            completed.State.Current.Should().HaveTrail("A");
            completed.State.Current.Should().HaveTranscript("A-1", "A-2");
            completed.State.Current.Should().HaveChoices("Choose B");
            completed.State.Back.Should().BeEmpty();
            completed.State.Forward.Should().BeEmpty();
            AssertNoEffect(completed.Effect);
        }

        [Fact]
        public void Should_IgnoreTheFollowRequest_When_TheTargetIsOutsideTheCurrentChoices()
        {
            var entryA = CreateEntry("A", ["A-1"], "B");
            var invalidTarget = CreateEntryId("C");
            var state = StartWith(entryA);

            var update = ReaderReducer.Update(state, new FollowEntry(invalidTarget));

            update.State.Should().BeSameAs(state);
            update.State.IsLoading.Should().BeFalse();
            update.State.Current.Should().HaveTrail("A");
            update.State.Current.Should().HaveChoices("Choose B");
            AssertNoEffect(update.Effect);
        }

        [Fact]
        public void Should_IgnoreTheFollowRequest_When_TheCurrentEntryIsAnEnding()
        {
            var entryA = CreateEntry("A", ["A-1"], "B");
            var entryB = CreateEntry("B", ["B-1"]);
            var invalidTarget = CreateEntryId("C");
            var state = StartWith(entryA);
            state = FollowTo(state, entryB);

            var update = ReaderReducer.Update(state, new FollowEntry(invalidTarget));

            update.State.Should().BeSameAs(state);
            update.State.IsLoading.Should().BeFalse();
            update.State.Current.Should().HaveTrail("A", "B");
            update.State.Current.CurrentChoices.Should().BeEmpty();
            AssertNoEffect(update.Effect);
        }

        [Fact]
        public void Should_ReloadTheStartingEntryAndClearHistory_When_Restarting()
        {
            var entryA = CreateEntry("A", ["A-1"], "B");
            var entryB = CreateEntry("B", ["B-1"], "C");
            var entryC = CreateEntry("C", ["C-1"]);

            var state = StartWith(entryA);
            state = FollowTo(state, entryB);
            state = FollowTo(state, entryC);

            var started = ReaderReducer.Update(state, new Restart());

            started.State.IsLoading.Should().BeTrue();
            started.State.Current.Should().HaveTrail("A", "B", "C");
            started.State.Back.Should().HaveTrails(["A", "B"], ["A"]);
            AssertLoadEffect(started.Effect, entryA.Id);

            var completed = ReaderReducer.Update(
                started.State,
                new EntryLoaded(Result<Entry, ReaderError>.Success(entryA)));

            completed.State.Current.Should().HaveTrail("A");
            completed.State.Back.Should().BeEmpty();
            completed.State.Forward.Should().BeEmpty();
            AssertNoEffect(completed.Effect);
        }

        [Fact]
        public void Should_PreserveTheCurrentFrameAndHistory_When_TheFollowedEntryIsMissing()
        {
            var entryA = CreateEntry("A", ["A-1"], "B");
            var entryB = CreateEntry("B", ["B-1"], "C", "D");
            var entryC = CreateEntry("C", ["C-1"]);
            var targetD = CreateEntryId("D");

            var state = StartWith(entryA);
            state = FollowTo(state, entryB);
            state = FollowTo(state, entryC);
            state = ReaderReducer.Update(state, new GoBack()).State;

            var started = ReaderReducer.Update(state, new FollowEntry(targetD));

            started.State.IsLoading.Should().BeTrue();
            started.State.Current.Should().HaveTrail("A", "B");
            started.State.Back.Should().HaveTrails(["A"]);
            started.State.Forward.Should().HaveTrails(["A", "B", "C"]);
            AssertLoadEffect(started.Effect, targetD);

            var completed = ReaderReducer.Update(
                started.State,
                new EntryLoaded(Result<Entry, ReaderError>.Failure(new EntryNotFound(targetD))));

            completed.State.IsLoading.Should().BeFalse();
            completed.State.Current.Should().HaveTrail("A", "B");
            completed.State.Back.Should().HaveTrails(["A"]);
            completed.State.Forward.Should().HaveTrails(["A", "B", "C"]);
            AssertNoEffect(completed.Effect);
        }
    }
}
