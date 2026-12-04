using FluentAssertions;
using Gamebook.Domain.Characters;

namespace Gamebook.Domain.Tests.Characters;

public partial class SpeakerTagParserTests
{
    public sealed class SpeakerNames : SpeakerTagParserTests
    {
        [Fact]
        public void Should_ListDistinctSpeakersInOrderOfFirstAppearance()
        {
            SpeakerTagParser.SpeakerNames("[Ann]: a\n[Bob]: b\n[ann]: c\nplain").Should().Equal("Ann", "Bob");
        }
    }
}
