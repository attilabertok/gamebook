using AutoFixture;
using Avalonia.Media;
using FluentAssertions;
using Gamebook.Domain;
using Gamebook.Editor.Views;
using GameBook.Testing.Common;

namespace Gamebook.Desktop.Tests.Editor;

[Trait("Category", "Unit")]
public sealed class ColourContrastTests
{
    [Fact]
    public void Matching_text_and_background_produce_an_advisory()
    {
        var fixture = new GamebookFixture();
        var colour = fixture.Create<NameColor>();
        var background = new SolidColorBrush(Color.FromRgb(colour.R, colour.G, colour.B));

        ColourContrastConverter.Warning(colour, background).Should().NotBeEmpty();
    }

    [Fact]
    public void Black_text_on_white_has_no_advisory()
    {
        var black = NameColor.FromRgb(byte.MinValue, byte.MinValue, byte.MinValue);

        ColourContrastConverter.Warning(black, Brushes.White).Should().BeEmpty();
    }
}
