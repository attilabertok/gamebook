using FluentAssertions;

namespace Gamebook.Domain.Tests;

public sealed class NameColorTests
{
    [Theory]
    [InlineData("#ffb300")]
    [InlineData("FFB300")]
    [InlineData("  #FFB300 ")]
    public void TryParse_AcceptsValidHexAndNormalizes(string input)
    {
        var hex = NameColor.TryParse(input).Match(color => color.Hex, () => "none");

        hex.Should().Be("#FFB300");
    }

    [Fact]
    public void TryParse_ExpandsShortHex()
    {
        NameColor.TryParse("#fb0").Match(color => color.Hex, () => "none").Should().Be("#FFBB00");
    }

    [Theory]
    [InlineData("#12")]
    [InlineData("zzzzzz")]
    [InlineData("#12345")]
    [InlineData("#1234567")]
    [InlineData("")]
    [InlineData(null)]
    public void TryParse_RejectsInvalidInput(string? input)
    {
        NameColor.TryParse(input).Match(_ => true, () => false).Should().BeFalse();
    }

    [Fact]
    public void FromRgb_ExposesChannelsAndHex()
    {
        var color = NameColor.FromRgb(255, 179, 0);

        color.Hex.Should().Be("#FFB300");
        (color.R, color.G, color.B).Should().Be((255, 179, 0));
        NameColor.Default.Hex.Should().Be("#FFB300");
    }
}
