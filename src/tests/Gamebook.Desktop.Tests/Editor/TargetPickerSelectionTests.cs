using AutoFixture;
using FluentAssertions;
using Gamebook.Domain;
using Gamebook.Domain.Ids;
using Gamebook.Editor.ViewModels;
using GameBook.Testing.Common;

namespace Gamebook.Desktop.Tests.Editor;

[Trait("Category", "Unit")]
public sealed class TargetPickerSelectionTests
{
    [Fact]
    public void Filtering_out_the_selected_target_disables_confirmation()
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
