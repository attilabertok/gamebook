using Avalonia.Media;
using FluentAssertions;
using Gamebook.Domain.Characters;
using Gamebook.Editor.Characters.Colors;

namespace Gamebook.Desktop.Tests.Unit.Editor.Characters.Colors;

public partial class ColorEditorViewModelTests
{
    public sealed class SetR : ColorEditorViewModelTests
    {
        [Fact]
        public void Should_UpdateHexAndPickerColor_When_AChannelChanges()
        {
            var editor = new ColorEditorViewModel(NameColor.FromRgb(0, 0, 0));

            editor.R = 10;

            editor.Hex.Should().Be("#0A0000");
            editor.PickerColor.Should().Be(Color.FromRgb(10, 0, 0));
        }
    }
}
