using FluentAssertions;

namespace Gamebook.Domain.Tests;

public sealed class SpeakerTagParserTests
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
    public void Should_ParseEachLine_When_TaggedDialogueAndNarrationShareAParagraph(string text)
    {
        SpeakerTagParser.Parse(text).Should().Equal(
            new StoryLine("Ann", "a"),
            new StoryLine("Bob", "b"),
            new StoryLine(null, "plain"));
    }

    [Fact]
    public void Should_KeepEmptyLines()
    {
        SpeakerTagParser.Parse(string.Empty).Should().Equal(new StoryLine(null, string.Empty));
        SpeakerTagParser.Parse("a\n\nb").Should().HaveCount(3);
    }

    [Fact]
    public void Should_RenameAndCountMatchingSpeakerTagsRegardlessOfCase()
    {
        var (text, count) = SpeakerTagParser.Rename("[Ann]: a\n[Bob]: b\n[ann]: c", "Ann", "Anna");

        text.Should().Be("[Anna]: a\n[Bob]: b\n[Anna]: c");
        count.Should().Be(2);
    }

    [Fact]
    public void Should_PreserveTextAndReportZeroRenames_When_ATagIsMidLine()
    {
        var (text, count) = SpeakerTagParser.Rename("x [Ann]: a", "Ann", "Anna");

        text.Should().Be("x [Ann]: a");
        count.Should().Be(0);
    }

    [Fact]
    public void Should_CountLinesForTheRequestedSpeakerRegardlessOfCase()
    {
        SpeakerTagParser.CountLines("[Ann]: a\n[Bob]: b\n[ANN]: c", "ann").Should().Be(2);
    }

    [Fact]
    public void Should_ListDistinctSpeakersInOrderOfFirstAppearance()
    {
        SpeakerTagParser.SpeakerNames("[Ann]: a\n[Bob]: b\n[ann]: c\nplain").Should().Equal("Ann", "Bob");
    }
}
