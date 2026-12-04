using AutoFixture;
using FluentAssertions;
using Gamebook.Domain.Entries;
using Gamebook.Editor.TargetSelection;
using Gamebook.Testing.Common;

namespace Gamebook.Desktop.Tests.Unit.Editor.TargetSelection;

public partial class TargetPickerViewModelTests
{
    public sealed class SearchText : TargetPickerViewModelTests
    {
        [Fact]
        public void Should_DisableConfirmation_When_TheFilterHidesTheSelectedTarget()
        {
            var fixture = new GamebookFixture();
            var model = new TargetPickerViewModel(fixture.CreateMany<EntryId>());
            model.SelectedTarget = model.FilteredTargets[0];

            model.SearchText = fixture.Create<EntryCode>().Value;

            model.FilteredTargets.Should().BeEmpty();
            model.SelectedTarget.Should().BeNull();
            model.CanSelect.Should().BeFalse();
        }
    }
}
