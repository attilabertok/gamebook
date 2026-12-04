using FluentAssertions;
using Gamebook.Domain.Characters;

namespace Gamebook.Domain.Tests.Characters;

public partial class NameColorTests
{
    public sealed class FromRgb : NameColorTests
    {
        [Fact]
        public void Should_ExposeTheDefaultRgbChannelsAndTheirCanonicalHex()
        {
            var color = NameColor.FromRgb(255, 179, 0);

            color.Hex.Should().Be("#FFB300");
            (color.R, color.G, color.B).Should().Be((255, 179, 0));
            NameColor.Default.Hex.Should().Be("#FFB300");
        }
    }
}
