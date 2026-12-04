using AutoFixture;
using FluentAssertions;
using Gamebook.Editor.Characters;

namespace Gamebook.Desktop.Tests.Unit.Editor.Characters;

public partial class CharacterItemViewModelTests
{
    public sealed class Revert(ITestOutputHelper output) : CharacterItemViewModelTests(output)
    {
        [Fact]
        public void Should_UpdatePendingColorAndDependentProperties_When_EditingAndReverting()
        {
            var fixture = CreateFixture();
            var item = fixture.Create<CharacterItemViewModel>();
            var original = item.PersistedColor;
            var changed = DifferentColor(original);
            var changes = ObserveChanges(item);
            item.ColorEditor.Hex = changed.Hex;
            item.Color.Should().Be(changed);
            item.IsColorPending.Should().BeTrue();
            item.HasPendingColour.Should().BeTrue();
            item.CanApplyColour.Should().BeTrue();
            changes.Should().Contain(
            [
                nameof(CharacterItemViewModel.Color),
                nameof(CharacterItemViewModel.SwatchBrush),
                nameof(CharacterItemViewModel.IsColorPending),
                nameof(CharacterItemViewModel.HasPendingColour),
                nameof(CharacterItemViewModel.CanApplyColour),
            ]);
            Report("edited-colour", item, changes);

            changes.Clear();
            item.Revert();
            item.Color.Should().Be(original);
            item.IsColorPending.Should().BeFalse();
            item.HasPendingColour.Should().BeFalse();
            item.CanApplyColour.Should().BeFalse();
            Report("reverted-colour", item, changes);
        }
    }
}
