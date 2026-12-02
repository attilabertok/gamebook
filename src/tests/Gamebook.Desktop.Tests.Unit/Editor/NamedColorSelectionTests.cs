using AutoFixture;
using Avalonia.Media;
using FluentAssertions;
using Gamebook.Domain;
using Gamebook.Editor.ViewModels;
using Gamebook.Testing.Common;
using Gamebook.UI.Palettes;

namespace Gamebook.Desktop.Tests.Editor;

public sealed class NamedColorSelectionTests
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

    [Fact]
    public void Should_SynchronizeEditorsAndRaiseOneColorChange_When_SelectingANamedColor()
    {
        var fixture = CreateFixture();
        var editor = fixture.Create<ColorEditorViewModel>();
        var choice = fixture.Data.PickRandom(editor.KnownColors.Where(option => option.Color != editor.Color).ToArray());
        var changed = new List<NameColor>();
        editor.ColorChanged += changed.Add;

        editor.SelectedKnownColor = choice;

        editor.SelectedKnownColor.Should().BeSameAs(choice);
        editor.Hex.Should().Be(choice.Color.Hex);
        (editor.R, editor.G, editor.B).Should().Be(((int)choice.Color.R, (int)choice.Color.G, (int)choice.Color.B));
        editor.PickerColor.Should().Be(choice.SwatchBrush.Color);
        editor.HexError.Should().BeEmpty();
        changed.Should().Equal(choice.Color);
    }

    [Fact]
    public void Should_SelectTheMatchingNamedColorOrClearTheSelectionForACustomColor()
    {
        var fixture = CreateFixture();
        var editor = fixture.Create<ColorEditorViewModel>();

        editor.Hex = "#f00";
        editor.SelectedKnownColor!.Name.Should().Be("Red");
        editor.G = byte.MaxValue;
        editor.SelectedKnownColor!.Name.Should().Be("Yellow");
        editor.PickerColor = Colors.Blue;
        editor.SelectedKnownColor!.Name.Should().Be("Blue");

        var custom = fixture.CreateMany<NameColor>().First(color => editor.KnownColors.All(choice => choice.Color != color));
        editor.Hex = custom.Hex;
        editor.SelectedKnownColor.Should().BeNull();
        editor.Color.Should().Be(custom);
    }

    [Fact]
    public void Should_RepairInvalidHexWithoutRaisingColorChanged_When_ReselectingTheLastValidColor()
    {
        var fixture = CreateFixture();
        var editor = fixture.Create<ColorEditorViewModel>();
        var choice = fixture.Data.PickRandom(editor.KnownColors.ToArray());
        editor.SetColor(choice.Color);
        var changed = new List<NameColor>();
        var selections = new List<NamedColor?>();
        editor.ColorChanged += changed.Add;
        editor.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(ColorEditorViewModel.SelectedKnownColor))
            {
                selections.Add(editor.SelectedKnownColor);
            }
        };

        editor.Hex = fixture.Data.Random.String2(fixture.RepeatCount, "ghijklmnopqrstuvwxyz");
        editor.SelectedKnownColor.Should().BeNull();
        editor.HexError.Should().NotBeEmpty();
        editor.SelectedKnownColor = choice;

        editor.Hex.Should().Be(choice.Color.Hex);
        editor.HexError.Should().BeEmpty();
        editor.SelectedKnownColor.Should().BeSameAs(choice);
        selections.Should().Equal([null, choice]);
        changed.Should().BeEmpty();
    }

    [Fact]
    public void Should_PreserveShortHexAndIgnoreEmptySelection_When_SelectionIsReportedBack()
    {
        var editor = CreateFixture().Create<ColorEditorViewModel>();
        const string shortRedHex = "#f00";
        editor.Hex = shortRedHex;
        var changed = new List<NameColor>();
        editor.ColorChanged += changed.Add;

        editor.SelectedKnownColor = editor.SelectedKnownColor;
        editor.SelectedKnownColor = null;

        editor.Hex.Should().Be(shortRedHex);
        editor.SelectedKnownColor!.Name.Should().Be("Red");
        changed.Should().BeEmpty();
    }

    [Fact]
    public void Should_RestoreTheNamedSelectionWithoutRaisingColorChanged_When_ResettingTheColor()
    {
        var fixture = CreateFixture();
        var editor = fixture.Create<ColorEditorViewModel>();
        var choice = fixture.Data.PickRandom(editor.KnownColors.ToArray());
        editor.Hex = fixture.Data.Random.String2(fixture.RepeatCount, "ghijklmnopqrstuvwxyz");
        var changed = new List<NameColor>();
        editor.ColorChanged += changed.Add;

        editor.SetColor(choice.Color);

        editor.SelectedKnownColor.Should().BeSameAs(choice);
        editor.Hex.Should().Be(choice.Color.Hex);
        editor.HexError.Should().BeEmpty();
        changed.Should().BeEmpty();
    }

    private static GamebookFixture CreateFixture()
    {
        var fixture = new GamebookFixture();
        fixture.Customize<ColorEditorViewModel>(composer => composer.OmitAutoProperties());
        return fixture;
    }
}
