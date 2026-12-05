using FluentAssertions;
using Gamebook.Domain.Characters;

namespace Gamebook.Domain.Tests.Characters;

public partial class SpeakerTagParserTests
{
    public sealed class Rename : SpeakerTagParserTests
    {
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
        public void Should_RenameSpeakerTagsAfterACarriageReturn()
        {
            var (text, count) = SpeakerTagParser.Rename("Intro\r[Ann]: hi", "Ann", "Anna");

            text.Should().Be("Intro\r[Anna]: hi");
            count.Should().Be(1);
        }
    }
}
