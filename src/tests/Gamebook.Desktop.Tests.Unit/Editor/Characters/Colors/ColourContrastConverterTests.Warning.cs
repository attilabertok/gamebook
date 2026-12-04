using AutoFixture;
using Avalonia.Media;
using FluentAssertions;
using Gamebook.Domain.Characters;
using Gamebook.Editor.Characters.Colors;
using Gamebook.Testing.Common;

namespace Gamebook.Desktop.Tests.Unit.Editor.Characters.Colors;

public partial class ColourContrastConverterTests
{
    public sealed class Warning : ColourContrastConverterTests
    {
        [Fact]
        public void Should_WarnAboutContrast_When_TextMatchesTheBackground()
        {
            var fixture = new GamebookFixture();
            var colour = fixture.Create<NameColor>();
            var background = new SolidColorBrush(Color.FromRgb(colour.R, colour.G, colour.B));

            ColourContrastConverter.Warning(colour, background).Should().NotBeEmpty();
        }

        [Fact]
        public void Should_OmitTheContrastWarning_When_TextIsBlackOnWhite()
        {
            var black = NameColor.FromRgb(byte.MinValue, byte.MinValue, byte.MinValue);

            ColourContrastConverter.Warning(black, Brushes.White).Should().BeEmpty();
        }
    }
}
