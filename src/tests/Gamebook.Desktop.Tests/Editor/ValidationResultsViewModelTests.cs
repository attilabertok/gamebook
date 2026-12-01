using System.Collections.Immutable;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using FluentAssertions;
using Gamebook.Application;
using Gamebook.Application.Authoring;
using Gamebook.Domain;
using Gamebook.Domain.Errors;
using Gamebook.Domain.Foundation;
using Gamebook.Domain.Ids;
using Gamebook.Editor.Services;
using Gamebook.Editor.ViewModels;
using Gamebook.Infrastructure.Persistence;
using IEditorWindowOperationLifetime = Gamebook.UI.IWindowOperationLifetime;

namespace Gamebook.Desktop.Tests.Editor;

[Collection(nameof(AvaloniaTestCollection))]
public sealed class ValidationResultsViewModelTests
{
    [Trait("Category", "Unit")]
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

    [Trait("Category", "Component")]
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

    [Trait("Category", "Acceptance")]
    [AvaloniaFact]
    public async Task Validate_button_opens_a_related_result_through_the_dirty_navigation_guard()
    {
        var source = EditorTestSupport.CreateEntry("2A", "Source.");
        var target = EditorTestSupport.CreateEntry("2B", "Target.");
        var store = new FakeGamebookStore(source, target);
        var starts = new TrackingStartEntryStore();
        var authoring = new EditorAuthoringService(store, starts);
        var editor = new EntryEditorViewModel(authoring, store);
        var viewModel = new MainWindowViewModel(store, editor, EditorTestSupport.CreateCharacters(editor));
        var dialogs = new ValidationWorkflowDialogService(source.Id, target.Id);
        var lifetime = new RecordingWindowOperationLifetime();
        var confirmation = new FakeDraftConfirmationService(UnsavedChangesDecision.Discard);
        var navigation = new EditorNavigationService(editor, confirmation);
        var window = new Gamebook.Editor.MainWindow(
            viewModel,
            dialogs,
            new Gamebook.Editor.UiOperationGuard(dialogs),
            lifetime,
            Gamebook.Editor.EditorDatabaseSelectionWorkflow.CreateWindowFactory(new(), new()),
            confirmation,
            navigation);
        await viewModel.SelectEntryAsync(source.Id, TestContext.Current.CancellationToken);
        editor.Prose = "Unsaved source.";

        var menu = window.GetLogicalDescendants().OfType<Menu>().Single();
        var file = menu.Items.OfType<MenuItem>().Single(item => item.Header is "_File");
        file.Items.OfType<MenuItem>().Select(item => item.Header).Should().Equal("New book…", "Open book…", "Recent books");
        var actions = menu.Items.OfType<MenuItem>().Single(item => item.Header is "_Actions");
        var validateButton = actions.Items.OfType<MenuItem>().Single(item => item.Header is "Validate book");
        validateButton.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));

        await lifetime.WaitForTrackedOperationAsync(TestContext.Current.CancellationToken);

        starts.SavedStarts.Should().Equal([source.Id]);
        dialogs.StartSelectionCalls.Should().Be(1);
        dialogs.ResultsCalls.Should().Be(1);
        confirmation.Calls.Should().Be(1);
        viewModel.SelectedEntryId.Should().Be(target.Id);
        editor.Prose.Should().Be("Target.");
    }

    private sealed class TrackingStartEntryStore : IGamebookStartEntryStore
    {
        private Option<EntryId> configuredStart = Option<EntryId>.None();

        public List<EntryId> SavedStarts { get; } = [];

        public Task<Result<Option<EntryId>, ReaderError>> LoadStartEntry(CancellationToken cancellationToken = default) =>
            Task.FromResult(Result<Option<EntryId>, ReaderError>.Success(configuredStart));

        public Task<Result<Option<EntryId>, ReaderError>> SaveStartEntry(
            Option<EntryId> startEntryId,
            CancellationToken cancellationToken = default)
        {
            configuredStart = startEntryId;
            _ = startEntryId.Match(
                onSome: entryId =>
                {
                    SavedStarts.Add(entryId);
                    return true;
                },
                onNone: static () => false);
            return Task.FromResult(Result<Option<EntryId>, ReaderError>.Success(startEntryId));
        }
    }

    private sealed class ValidationWorkflowDialogService(EntryId startEntryId, EntryId entryToOpen)
        : IDialogService
    {
        public int StartSelectionCalls { get; private set; }

        public int ResultsCalls { get; private set; }

        public Task ShowErrorAsync(string message, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<EntryId?> SelectValidationStartEntryAsync(
            Window? owner,
            TargetPickerViewModel picker,
            CancellationToken cancellationToken = default)
        {
            StartSelectionCalls++;
            picker.FilteredTargets.Should().Contain(option => option.EntryId == startEntryId);
            return Task.FromResult<EntryId?>(startEntryId);
        }

        public Task<SavedContentDecision> ConfirmValidationScopeAsync(Window? owner, CancellationToken cancellationToken = default) =>
            Task.FromResult(SavedContentDecision.UseSavedVersion);

        public Task<EntryId?> ShowValidationResultsAsync(
            Window? owner,
            ValidationResultsViewModel results,
            CancellationToken cancellationToken = default)
        {
            ResultsCalls++;
            results.Results.Should().Contain(result => result.Severity == ValidationSeverity.Info
                    && result.Code == "ending"
                    && result.EntryId == entryToOpen);
            return Task.FromResult<EntryId?>(entryToOpen);
        }
    }

    private sealed class FakeDraftConfirmationService(UnsavedChangesDecision decision)
        : IEditorDraftConfirmationService
    {
        public int Calls { get; private set; }

        public Task<bool> ConfirmDiscardDraftAsync(Window? owner, CancellationToken cancellationToken = default) =>
            Task.FromResult(false);

        public Task<UnsavedChangesDecision> ConfirmUnsavedChangesAsync(
            Window? owner,
            CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.FromResult(decision);
        }
    }

    private sealed class RecordingWindowOperationLifetime : IEditorWindowOperationLifetime
    {
        private readonly TaskCompletionSource<Task> trackedOperation =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public CancellationToken OperationCancellationToken => CancellationToken.None;

        public bool IsShutdownRequested => false;

        public Task TrackAsync(Func<CancellationToken, Task> operation)
        {
            var trackedOperation = operation(CancellationToken.None);
            this.trackedOperation.TrySetResult(trackedOperation);
            return trackedOperation;
        }

        public Task ShutdownAsync() => Task.CompletedTask;

        public async Task WaitForTrackedOperationAsync(CancellationToken cancellationToken = default)
        {
            var operation = await trackedOperation.Task.WaitAsync(cancellationToken);
            await operation.WaitAsync(cancellationToken);
        }
    }
}
