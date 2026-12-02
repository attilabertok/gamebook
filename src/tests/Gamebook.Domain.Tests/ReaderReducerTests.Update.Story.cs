using FluentAssertions;
using Gamebook.Domain.Messages;
using Gamebook.Testing.Common;

namespace Gamebook.Domain.Tests;

public sealed partial class ReaderReducerTests
{
    public sealed class UpdateStory
    {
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
