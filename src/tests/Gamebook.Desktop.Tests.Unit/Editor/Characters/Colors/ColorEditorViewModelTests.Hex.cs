using Avalonia.Media;
using FluentAssertions;
using Gamebook.Domain.Characters;
using Gamebook.Editor.Characters.Colors;

namespace Gamebook.Desktop.Tests.Unit.Editor.Characters.Colors;

public partial class ColorEditorViewModelTests
{
    public sealed class Hex : ColorEditorViewModelTests
    {
        [Fact]
        public void Should_UpdateChannelsAndPickerColor_When_HexChanges()
        {
            var editor = new ColorEditorViewModel(NameColor.Default);

            editor.Hex = "#00ff00";

            editor.R.Should().Be(0);
            editor.G.Should().Be(255);
            editor.B.Should().Be(0);
            editor.PickerColor.Should().Be(Color.FromRgb(0, 255, 0));
            editor.Color.Should().Be(NameColor.FromRgb(0, 255, 0));
            editor.HexError.Should().BeEmpty();
        }

        [Fact]
        public void Should_KeepTheLastValidColorAndReportAnError_When_HexIsInvalid()
        {
            var editor = new ColorEditorViewModel(NameColor.FromRgb(1, 2, 3));

            editor.Hex = "#zzz";

            editor.Color.Should().Be(NameColor.FromRgb(1, 2, 3));
            editor.PickerColor.Should().Be(Color.FromRgb(1, 2, 3));
            editor.HexError.Should().NotBeEmpty();

            editor.Hex = "#fff";

            editor.HexError.Should().BeEmpty();
            editor.Color.Should().Be(NameColor.FromRgb(255, 255, 255));
        }

        [Fact]
        public void Should_NotifyEachSynchronizedPropertyAndRaiseColorChangedOnce_When_TheColorChanges()
        {
            var editor = new ColorEditorViewModel(NameColor.FromRgb(0, 0, 0));
            var changed = new List<string?>();
            var colors = new List<NameColor>();
            editor.PropertyChanged += (_, e) => changed.Add(e.PropertyName);
            editor.ColorChanged += colors.Add;

            editor.Hex = "#112233";

            changed.Should().BeEquivalentTo(
                [
                    nameof(ColorEditorViewModel.Hex),
                    nameof(ColorEditorViewModel.R),
                    nameof(ColorEditorViewModel.G),
                    nameof(ColorEditorViewModel.B),
                    nameof(ColorEditorViewModel.PickerColor),
                    nameof(ColorEditorViewModel.Color),
                    nameof(ColorEditorViewModel.SelectedKnownColor),
                ],
                options => options.WithoutStrictOrdering());
            colors.Should().Equal([NameColor.FromRgb(0x11, 0x22, 0x33)]);
        }
    }
}
