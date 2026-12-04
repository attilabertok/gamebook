using FluentAssertions;
using Gamebook.Domain.Characters;
using Gamebook.Editor.Characters.Colors;

namespace Gamebook.Desktop.Tests.Unit.Editor.Characters.Colors;

public partial class ColorEditorViewModelTests
{
    public sealed class SetG : ColorEditorViewModelTests
    {
        [Theory]
        [InlineData(-1)]
        [InlineData(256)]
        public void Should_RejectChannelValuesOutsideTheByteRange(int value)
        {
            var editor = new ColorEditorViewModel(NameColor.FromRgb(5, 6, 7));
            var changed = new List<string?>();
            editor.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

            editor.G = value;

            editor.G.Should().Be(6);
            editor.Color.Should().Be(NameColor.FromRgb(5, 6, 7));
            changed.Should().Contain(nameof(ColorEditorViewModel.G));
        }
    }
}
