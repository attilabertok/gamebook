using FluentAssertions;

namespace Gamebook.Domain.Tests;

public sealed class SpeakerTagParserTests
{
    [Fact]
    public void Parse_ReadsSpeakerAndText()
    {
        SpeakerTagParser.Parse("[Ann]: Hello").Should().Equal(new StoryLine("Ann", "Hello"));
    }

    [Fact]
    public void Parse_AcceptsTagWithoutSpace()
    {
        SpeakerTagParser.Parse("[Ann]:Hello").Should().Equal(new StoryLine("Ann", "Hello"));
    }

    [Fact]
    public void Parse_LeavesNarrationWithoutSpeaker()
    {
        SpeakerTagParser.Parse("Narration").Should().Equal(new StoryLine(null, "Narration"));
    }

    [Theory]
    [InlineData("[Ann] hi")]
    [InlineData(" [Ann]: hi")]
    [InlineData("Say [Ann]: hi")]
    [InlineData("[]: hi")]
    public void Parse_IgnoresNonTags(string text)
    {
        SpeakerTagParser.Parse(text).Should().Equal(new StoryLine(null, text));
    }

    [Theory]
    [InlineData("[Ann]: a\n[Bob]: b\nplain")]
    [InlineData("[Ann]: a\r\n[Bob]: b\r\nplain")]
    public void Parse_ParsesEachPhysicalLine(string text)
    {
        SpeakerTagParser.Parse(text).Should().Equal(
            new StoryLine("Ann", "a"),
            new StoryLine("Bob", "b"),
            new StoryLine(null, "plain"));
    }

    [Fact]
    public void Parse_KeepsEmptyLines()
    {
        SpeakerTagParser.Parse(string.Empty).Should().Equal(new StoryLine(null, string.Empty));
        SpeakerTagParser.Parse("a\n\nb").Should().HaveCount(3);
    }

    [Fact]
    public void Rename_RewritesMatchingTagsCaseInsensitively()
    {
        var (text, count) = SpeakerTagParser.Rename("[Ann]: a\n[Bob]: b\n[ann]: c", "Ann", "Anna");

        text.Should().Be("[Anna]: a\n[Bob]: b\n[Anna]: c");
        count.Should().Be(2);
    }

    [Fact]
    public void Rename_DoesNotTouchMidLineTags()
    {
        var (text, count) = SpeakerTagParser.Rename("x [Ann]: a", "Ann", "Anna");

        text.Should().Be("x [Ann]: a");
        count.Should().Be(0);
    }

    [Fact]
    public void CountLines_CountsTaggedLines()
    {
        SpeakerTagParser.CountLines("[Ann]: a\n[Bob]: b\n[ANN]: c", "ann").Should().Be(2);
    }

    [Fact]
    public void SpeakerNames_ReturnsDistinctNames()
    {
        SpeakerTagParser.SpeakerNames("[Ann]: a\n[Bob]: b\n[ann]: c\nplain").Should().Equal("Ann", "Bob");
    }
}
