using FluentAssertions;
using Gamebook.Domain.Characters;

namespace Gamebook.Domain.Tests.Characters;

public partial class SpeakerTagParserTests
{
    public sealed class Parse : SpeakerTagParserTests
    {
        [Fact]
        public void Should_SeparateTheSpeakerFromTaggedText()
        {
            SpeakerTagParser.Parse("[Ann]: Hello").Should().Equal(new StoryLine("Ann", "Hello"));
        }

        [Fact]
        public void Should_RecognizeTheSpeaker_When_TextImmediatelyFollowsTheColon()
        {
            SpeakerTagParser.Parse("[Ann]:Hello").Should().Equal(new StoryLine("Ann", "Hello"));
        }

        [Fact]
        public void Should_PreserveUntaggedNarrationWithoutASpeaker()
        {
            SpeakerTagParser.Parse("Narration").Should().Equal(new StoryLine(null, "Narration"));
        }

        [Theory]
        [InlineData("[Ann] hi")]
        [InlineData(" [Ann]: hi")]
        [InlineData("Say [Ann]: hi")]
        [InlineData("[]: hi")]
        public void Should_KeepTheWholeLineAsNarration_When_TheTagIsMalformedOrMisplaced(string text)
        {
            SpeakerTagParser.Parse(text).Should().Equal(new StoryLine(null, text));
        }

        [Theory]
        [InlineData("[Ann]: a\n[Bob]: b\nplain")]
        [InlineData("[Ann]: a\r\n[Bob]: b\r\nplain")]
        [InlineData("[Ann]: a\r[Bob]: b\rplain")]
        public void Should_ParseEachLine_When_TaggedDialogueAndNarrationShareAParagraph(string text)
        {
            SpeakerTagParser.Parse(text).Should().Equal(
                new StoryLine("Ann", "a"),
                new StoryLine("Bob", "b"),
                new StoryLine(null, "plain"));
        }

        [Fact]
        public void Should_PreserveSourceOffsetsAfterSpeakerTagsAndCrLf()
        {
            const string text = "@[Mira](a\r\n[Bob)]: @[Ivo](captain))";

            SpeakerTagParser.ParseWithOffsets(text).Should().Equal(
                (new StoryLine(null, "@[Mira](a"), 0),
                (new StoryLine("Bob)", "@[Ivo](captain))"), 19));
        }

        [Fact]
        public void Should_KeepEmptyLines()
        {
            SpeakerTagParser.Parse(string.Empty).Should().Equal(new StoryLine(null, string.Empty));
            SpeakerTagParser.Parse("a\n\nb").Should().HaveCount(3);
        }
    }
}
