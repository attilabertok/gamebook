using Avalonia;
using FluentAssertions;
using GameBook.Testing.Common;
using Gamebook.UI;

namespace Gamebook.Desktop.Tests.Editor;

public sealed class WindowSizingTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(1.5)]
    [InlineData(2)]
    public void Content_limits_follow_the_working_area_at_each_display_scale(double displayScale)
    {
        var fixture = new GamebookFixture();
        var workingArea = new PixelRect(default, new PixelSize(fixture.Data.Random.Int(min: 1), fixture.Data.Random.Int(min: 1)));

        var available = WindowSizing.AvailableContentSize(workingArea, displayScale);

        available.Width.Should().BePositive().And.BeLessThan(workingArea.Width / displayScale);
        available.Height.Should().BePositive().And.BeLessThan(workingArea.Height / displayScale);
    }
}
