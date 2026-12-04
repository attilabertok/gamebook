using FluentAssertions;
using Gamebook.Domain.Characters;
using Gamebook.UI.Palettes;

namespace Gamebook.Desktop.Tests.Unit.UI.Palettes;

public partial class NamedColorsTests
{
    public sealed class All : NamedColorsTests
    {
        [Fact]
        public void Should_SortPaletteNamesAndGroupAliasesByRgbValue()
        {
            var choices = NamedColors.All;

            choices.Select(choice => choice.Name).Should().BeInAscendingOrder(StringComparer.Ordinal);
            choices.Select(choice => choice.Color).Should().OnlyHaveUniqueItems();
            choices.Should().Contain(choice => choice.Name == "Red" && choice.Color == NameColor.FromRgb(byte.MaxValue, byte.MinValue, byte.MinValue));
            choices.Should().Contain(choice => choice.Name == "Aqua / Cyan");
            choices.Should().NotContain(choice => choice.Name == "Transparent" || choice.Name == "Control");
        }
    }
}
