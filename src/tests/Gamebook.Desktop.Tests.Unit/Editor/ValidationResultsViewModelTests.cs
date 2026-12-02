using FluentAssertions;
using Gamebook.Application.Authoring;
using Gamebook.Editor.ViewModels;

namespace Gamebook.Desktop.Tests.Editor;

public sealed class ValidationResultsViewModelTests
{
    [Fact]
    public void Results_expose_structured_issue_details_and_only_open_related_entries()
    {
        var relatedEntry = EditorTestSupport.CreateEntryId("Act I", "Chapter 2", "Library", "4A");
        var results = new ValidationResultsViewModel(
        [
            new ValidationIssue(
                ValidationSeverity.Error,
                "broken-target",
                "A choice points to a missing entry.",
                relatedEntry),
            new ValidationIssue(
                ValidationSeverity.Info,
                "ending",
                "This entry has no choices.")
        ]);

        var brokenTarget = results.Results[0];
        var ending = results.Results[1];

        brokenTarget.Severity.Should().Be(ValidationSeverity.Error);
        brokenTarget.Code.Should().Be("broken-target");
        brokenTarget.Message.Should().Be("A choice points to a missing entry.");
        brokenTarget.EntryId.Should().Be(relatedEntry);
        brokenTarget.EntryDisplayText.Should().Be("Act I / Chapter 2 / Library / 4A");
        ending.EntryId.Should().BeNull();
        ending.CanOpenEntry.Should().BeFalse();

        results.SelectedResult = brokenTarget;

        results.CanOpenSelectedEntry.Should().BeTrue();
        results.SelectedEntryId.Should().Be(relatedEntry);
    }
}
