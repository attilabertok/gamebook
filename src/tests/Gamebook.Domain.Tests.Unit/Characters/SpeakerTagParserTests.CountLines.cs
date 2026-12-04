using FluentAssertions;
using Gamebook.Domain.Characters;

namespace Gamebook.Domain.Tests.Characters;

public partial class SpeakerTagParserTests
{
    public sealed class CountLines : SpeakerTagParserTests
    {
        [Fact]
        public void Should_CountLinesForTheRequestedSpeakerRegardlessOfCase()
        {
            SpeakerTagParser.CountLines("[Ann]: a\n[Bob]: b\n[ANN]: c", "ann").Should().Be(2);
        }
    }
}
