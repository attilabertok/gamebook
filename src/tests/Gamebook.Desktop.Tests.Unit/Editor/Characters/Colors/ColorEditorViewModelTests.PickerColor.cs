using Avalonia.Media;
using FluentAssertions;
using Gamebook.Domain.Characters;
using Gamebook.Editor.Characters.Colors;

namespace Gamebook.Desktop.Tests.Unit.Editor.Characters.Colors;

public partial class ColorEditorViewModelTests
{
    public sealed class PickerColor : ColorEditorViewModelTests
    {
        [Fact]
        public void Should_UpdateHexAndChannels_When_PickerColorChanges()
        {
            var editor = new ColorEditorViewModel(NameColor.Default);

            editor.PickerColor = Color.FromRgb(1, 2, 3);

            editor.Hex.Should().Be("#010203");
            (editor.R, editor.G, editor.B).Should().Be((1, 2, 3));
        }
    }
}
