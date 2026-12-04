using FluentAssertions;
using Gamebook.Application.Authoring;
using Gamebook.Application.Authoring.BookValidation;
using Gamebook.Desktop.Testing.Common.Editor;
using Gamebook.Desktop.Testing.Common.Editor.StartingEntry;
using Gamebook.Domain.Entries;
using Gamebook.Editor.Entries;
using Gamebook.Editor.TargetSelection;
using Gamebook.Editor.Validation;
using Gamebook.Editor.Workspace;

namespace Gamebook.Desktop.Tests.Component.Editor.Validation;

public sealed class ValidationResultsViewModelTests
{
    [Theory]
    [InlineData("No issues found")]
    [InlineData("1 Error · 2 Warnings · 2 Info", ValidationSeverity.Error, ValidationSeverity.Warning, ValidationSeverity.Info, ValidationSeverity.Warning, ValidationSeverity.Info)]
    [InlineData("2 Errors · 1 Warning · 1 Info", ValidationSeverity.Error, ValidationSeverity.Warning, ValidationSeverity.Info, ValidationSeverity.Error)]
    [InlineData("1 Info · 1 Warning · 1 Error", ValidationSeverity.Info, ValidationSeverity.Warning, ValidationSeverity.Error)]
    public void Summary_counts_each_severity_in_first_seen_order(string expected, params ValidationSeverity[] severities)
    {
        var model = new ValidationResultsViewModel([.. severities.Select(severity => new ValidationIssue(severity, "example", "Example issue."))]);

        model.Summary.Should().Be(expected);
        model.SeverityFilters.Should().Equal("All", "Error", "Warning", "Info");
        model.SelectedSeverity = "Warning";
        model.FilteredResults.Select(result => result.Severity).Should().Equal(severities.Where(severity => severity == ValidationSeverity.Warning));
    }

    [Fact]
    public async Task ValidateGamebookAsync_requests_and_persists_a_start_before_presenting_results()
    {
        var start = EditorTestSupport.CreateEntry("2A", "Start.");
        var ending = EditorTestSupport.CreateEntry("2B", "Ending.");
        var store = new FakeGamebookStore(start, ending);
        var starts = new TrackingStartEntryStore();
        var authoring = new EditorAuthoringService(store, starts);
        var editor = new EntryEditorViewModel(authoring, store);
        var window = new MainWindowViewModel(store, editor, EditorTestSupport.CreateCharacters(editor));
        TargetPickerViewModel? requestedPicker = null;

        var results = await window.ValidateGamebookAsync(
            (picker, _) =>
            {
                requestedPicker = picker;
                return Task.FromResult<EntryId?>(start.Id);
            },
            TestContext.Current.CancellationToken);

        requestedPicker.Should().NotBeNull();
        requestedPicker!.FilteredTargets.Select(option => option.EntryId).ToArray().Should().Equal([start.Id, ending.Id]);
        starts.SavedStarts.Should().Equal([start.Id]);
        results!.Results.Should().Contain(result => result.Severity == ValidationSeverity.Info
                && result.Code == "ending"
                && result.EntryId == ending.Id);
    }
}
