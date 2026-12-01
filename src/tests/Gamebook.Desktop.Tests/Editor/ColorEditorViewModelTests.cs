using Avalonia.Media;
using FluentAssertions;
using Gamebook.Domain;
using Gamebook.Editor.ViewModels;

namespace Gamebook.Desktop.Tests.Editor;

[Trait("Category", "Unit")]
public sealed class ColorEditorViewModelTests
{
    [Fact]
    public void Hex_updates_channels_and_picker_color()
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
    public void Channel_updates_hex_and_picker_color()
    {
        var editor = new ColorEditorViewModel(NameColor.FromRgb(0, 0, 0));

        editor.R = 10;

        editor.Hex.Should().Be("#0A0000");
        editor.PickerColor.Should().Be(Color.FromRgb(10, 0, 0));
    }

    [Fact]
    public void Picker_color_updates_hex_and_channels()
    {
        var editor = new ColorEditorViewModel(NameColor.Default);

        editor.PickerColor = Color.FromRgb(1, 2, 3);

        editor.Hex.Should().Be("#010203");
        (editor.R, editor.G, editor.B).Should().Be((1, 2, 3));
    }

    [Fact]
    public void Invalid_hex_keeps_the_last_valid_color_and_sets_an_error()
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

    [Theory]
    [InlineData(-1)]
    [InlineData(256)]
    public void Channel_outside_range_is_rejected(int value)
    {
        var editor = new ColorEditorViewModel(NameColor.FromRgb(5, 6, 7));
        var changed = new List<string?>();
        editor.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        editor.G = value;

        editor.G.Should().Be(6);
        editor.Color.Should().Be(NameColor.FromRgb(5, 6, 7));
        changed.Should().Contain(nameof(ColorEditorViewModel.G));
    }

    [Fact]
    public void Changing_the_color_raises_each_synchronised_property_once_and_ColorChanged_once()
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

    [Fact]
    public void SetColor_updates_everything_without_raising_ColorChanged()
    {
        var editor = new ColorEditorViewModel(NameColor.Default);
        var raised = 0;
        editor.ColorChanged += _ => raised++;

        editor.SetColor(NameColor.FromRgb(9, 9, 9));

        editor.Hex.Should().Be("#090909");
        raised.Should().Be(0);
    }
}
