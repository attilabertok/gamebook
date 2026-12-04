using FluentAssertions;
using Gamebook.Application.Authoring;
using Gamebook.Application.Authoring.BookValidation;
using Gamebook.Desktop.Testing.Common.Editor;
using Gamebook.Desktop.Testing.Common.Editor.StartingEntry;
using Gamebook.Domain.Entries;
using Gamebook.Editor.Entries;
using Gamebook.Editor.TargetSelection;
using Gamebook.Editor.Workspace;

namespace Gamebook.Desktop.Tests.Component.Editor.Validation;

public sealed class ValidationResultsViewModelTests
{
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
