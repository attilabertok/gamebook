using Avalonia.Media;
using FluentAssertions;
using Gamebook.Domain;
using Gamebook.Editor.ViewModels;

namespace Gamebook.Desktop.Tests.Editor;

public sealed class ColorEditorViewModelTests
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
    public void Should_UpdateHexAndPickerColor_When_AChannelChanges()
    {
        var editor = new ColorEditorViewModel(NameColor.FromRgb(0, 0, 0));

        editor.R = 10;

        editor.Hex.Should().Be("#0A0000");
        editor.PickerColor.Should().Be(Color.FromRgb(10, 0, 0));
    }

    [Fact]
    public void Should_UpdateHexAndChannels_When_PickerColorChanges()
    {
        var editor = new ColorEditorViewModel(NameColor.Default);

        editor.PickerColor = Color.FromRgb(1, 2, 3);

        editor.Hex.Should().Be("#010203");
        (editor.R, editor.G, editor.B).Should().Be((1, 2, 3));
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

    [Fact]
    public void Should_UpdateHexWithoutRaisingColorChanged_When_SetColorIsCalled()
    {
        var editor = new ColorEditorViewModel(NameColor.Default);
        var raised = 0;
        editor.ColorChanged += _ => raised++;

        editor.SetColor(NameColor.FromRgb(9, 9, 9));

        editor.Hex.Should().Be("#090909");
        raised.Should().Be(0);
    }
}
