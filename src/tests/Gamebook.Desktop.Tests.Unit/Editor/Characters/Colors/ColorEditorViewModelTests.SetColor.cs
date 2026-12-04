using AutoFixture;
using FluentAssertions;
using Gamebook.Domain.Characters;
using Gamebook.Editor.Characters.Colors;

namespace Gamebook.Desktop.Tests.Unit.Editor.Characters.Colors;

public partial class ColorEditorViewModelTests
{
    public sealed class SetColor : ColorEditorViewModelTests
    {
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
    }
}
