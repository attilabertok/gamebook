using FluentAssertions;
using Gamebook.Domain.Characters;
using Gamebook.Domain.Entries;
using Gamebook.Domain.Errors;
using Gamebook.Domain.Foundation;
using Gamebook.Domain.Reading;
using Gamebook.Domain.Reading.Messages;
using Gamebook.Testing.Common;

namespace Gamebook.Domain.Tests.Reading;

public partial class ReaderReducerTests
{
    public sealed class Update : ReaderReducerTests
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
                new EntryLoaded(Result<Entry, ReaderErrorBase>.Success(entryA)));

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
                new EntryLoaded(Result<Entry, ReaderErrorBase>.Success(entryA)));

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
                new EntryLoaded(Result<Entry, ReaderErrorBase>.Failure(new EntryNotFound(targetD))));

            completed.State.IsLoading.Should().BeFalse();
            completed.State.Current.Should().HaveTrail("A", "B");
            completed.State.Back.Should().HaveTrails(["A"]);
            completed.State.Forward.Should().HaveTrails(["A", "B", "C"]);
            AssertNoEffect(completed.Effect);
        }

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

        [Fact]
        public void Should_KeepTranscriptParagraphsInVisitOrder_When_FollowingAChoice()
        {
            var entryA = CreateEntry("A", ["A-1", "A-2"], "B");
            var entryB = CreateEntry("B", ["B-1", "B-2"]);

            var state = StartWith(entryA);
            state = FollowTo(state, entryB);

            state.Current.Should().HaveTranscript("A-1", "A-2", "B-1", "B-2");
        }

        [Fact]
        public void Should_InterleaveSelectedChoicesAndRestoreStoryText_When_NavigatingHistory()
        {
            var entryA = CreateEntry("A", ["A-1"], "B");
            var entryB = CreateEntry("B", ["B-1"]);

            var state = FollowTo(StartWith(entryA), entryB);

            var blank = Paragraph.Empty.Text;
            var full = new[] { "A-1", blank, "Choose B", "B-1", blank };

            state.Current.Story.Select(item => item.Text).Should().Equal(full);
            state.Current.Story[2].IsChoice.Should().BeTrue();

            var back = ReaderReducer.Update(state, new GoBack()).State;
            back.Current.Story.Select(item => item.Text).Should().Equal(["A-1", blank]);

            var forward = ReaderReducer.Update(back, new GoForward()).State;
            forward.Current.Story.Select(item => item.Text).Should().Equal(full);
        }

        [Fact]
        public void Should_ExposeSpeakersAndNarrationOnStoryItems()
        {
            var entryA = CreateEntry("A", ["[Ann]: Hi\nNarration"], "B");
            var entryB = CreateEntry("B", ["B-1"]);

            var story = FollowTo(StartWith(entryA), entryB).Current.Story;

            story[0].Text.Should().Be("[Ann]: Hi\nNarration");
            story[0].Lines.Should().Equal(new StoryLine("Ann", "Hi"), new StoryLine(null, "Narration"));
            story[1].Lines.Should().Equal(new StoryLine(null, Paragraph.Empty.Text));
            story[2].IsChoice.Should().BeTrue();
            story[2].Lines.Should().Equal(new StoryLine(null, "Choose B"));
        }
    }
}
