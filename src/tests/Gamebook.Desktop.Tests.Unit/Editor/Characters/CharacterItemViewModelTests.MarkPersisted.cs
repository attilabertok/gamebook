using AutoFixture;
using FluentAssertions;
using Gamebook.Editor.Characters;

namespace Gamebook.Desktop.Tests.Unit.Editor.Characters;

public partial class CharacterItemViewModelTests
{
    public sealed class MarkPersisted(ITestOutputHelper output) : CharacterItemViewModelTests(output)
    {
        [Fact]
        public void Should_DisableApplyForInvalidHexAndClearPendingColorAfterMarkingItPersisted()
        {
            var fixture = CreateFixture();
            var item = fixture.Create<CharacterItemViewModel>();
            var changes = ObserveChanges(item);
            item.ColorEditor.Hex = "#" + fixture.Data.Random.String2(8);
            item.HasPendingColour.Should().BeTrue();
            item.CanApplyColour.Should().BeFalse();
            changes.Should().Contain(nameof(CharacterItemViewModel.HasPendingColour));
            changes.Should().Contain(nameof(CharacterItemViewModel.CanApplyColour));
            Report("invalid-colour", item, changes);

            changes.Clear();
            item.ColorEditor.Hex = DifferentColor(item.PersistedColor).Hex;
            Report("corrected-colour", item, changes);
            changes.Clear();
            item.MarkPersisted(item.Color);
            item.IsColorPending.Should().BeFalse();
            item.HasPendingColour.Should().BeFalse();
            item.CanApplyColour.Should().BeFalse();
            changes.Should().Equal(
                nameof(CharacterItemViewModel.PersistedColor),
                nameof(CharacterItemViewModel.IsColorPending),
                nameof(CharacterItemViewModel.HasPendingColour),
                nameof(CharacterItemViewModel.CanApplyColour));
            Report("persisted-colour", item, changes);

            changes.Clear();
            item.MarkPersisted(item.Color);
            changes.Should().Equal(
                nameof(CharacterItemViewModel.PersistedColor),
                nameof(CharacterItemViewModel.IsColorPending),
                nameof(CharacterItemViewModel.HasPendingColour),
                nameof(CharacterItemViewModel.CanApplyColour));
            Report("persisted-equal-colour", item, changes);
        }
    }
}
