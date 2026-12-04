using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using FluentAssertions;
using Gamebook.Application.Authoring;
using Gamebook.Application.Authoring.BookValidation;
using Gamebook.Desktop.Testing.Common.Editor;
using Gamebook.Desktop.Testing.Common.Editor.StartingEntry;
using Gamebook.Domain.Entries;
using Gamebook.Editor.BookSelection;
using Gamebook.Editor.Dialogs;
using Gamebook.Editor.Drafts;
using Gamebook.Editor.Entries;
using Gamebook.Editor.Navigation;
using Gamebook.Editor.TargetSelection;
using Gamebook.Editor.Validation;
using Gamebook.Editor.Workspace;
using IEditorWindowOperationLifetime = Gamebook.UI.Windowing.IWindowOperationLifetime;

namespace Gamebook.Desktop.Tests.Acceptance.Editor.Validation;

[Collection(nameof(AvaloniaTestCollection))]
public sealed class ValidationResultsViewModelTests
{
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
        var window = new MainWindow(
            viewModel,
            dialogs,
            new UiOperationGuard(dialogs),
            lifetime,
            EditorDatabaseSelectionWorkflow.CreateWindowFactory(new(), new()),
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
