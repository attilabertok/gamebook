using System.Collections.Immutable;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Gamebook.Application;
using Gamebook.Application.Authoring;
using Gamebook.Domain;
using Gamebook.Editor;
using Gamebook.Editor.Services;
using Gamebook.Editor.ViewModels;
using Gamebook.Infrastructure.Persistence;
using IEditorWindowOperationLifetime = Gamebook.UI.IWindowOperationLifetime;

namespace Gamebook.Desktop.Tests.Editor;

[Collection(nameof(AvaloniaTestCollection))]
public sealed class ValidationResultsViewModelTests
{
    [Fact]
    public void Results_expose_structured_issue_details_and_only_open_related_entries()
    {
        var relatedEntry = CreateEntryId("Act I", "Chapter 2", "Library", "4A");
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

        Assert.Equal(ValidationSeverity.Error, brokenTarget.Severity);
        Assert.Equal("broken-target", brokenTarget.Code);
        Assert.Equal("A choice points to a missing entry.", brokenTarget.Message);
        Assert.Equal(relatedEntry, brokenTarget.EntryId);
        Assert.Equal("Act I / Chapter 2 / Library / 4A", brokenTarget.EntryDisplayText);
        Assert.Null(ending.EntryId);
        Assert.False(ending.CanOpenEntry);

        results.SelectedResult = brokenTarget;

        Assert.True(results.CanOpenSelectedEntry);
        Assert.Equal(relatedEntry, results.SelectedEntryId);
    }

    [Fact]
    public async Task ValidateGamebookAsync_requests_and_persists_a_start_before_presenting_results()
    {
        var start = CreateEntry("2A", "Start.");
        var ending = CreateEntry("2B", "Ending.");
        var store = new FakeGamebookStore(start, ending);
        var starts = new TrackingStartEntryStore();
        var authoring = new EditorAuthoringService(store, starts);
        var editor = new EntryEditorViewModel(authoring, store);
        var window = new MainWindowViewModel(store, editor);
        TargetPickerViewModel? requestedPicker = null;

        var results = await window.ValidateGamebookAsync(
            (picker, _) =>
            {
                requestedPicker = picker;
                return Task.FromResult<EntryId?>(start.Id);
            },
            TestContext.Current.CancellationToken);

        Assert.NotNull(requestedPicker);
        Assert.Equal(
            [start.Id, ending.Id],
            requestedPicker!.FilteredTargets.Select(option => option.EntryId).ToArray());
        Assert.Equal([start.Id], starts.SavedStarts);
        Assert.Contains(
            results!.Results,
            result => result.Severity == ValidationSeverity.Info
                && result.Code == "ending"
                && result.EntryId == ending.Id);
    }

    [AvaloniaFact]
    public async Task Validate_button_opens_a_related_result_through_the_dirty_navigation_guard()
    {
        var source = CreateEntry("2A", "Source.");
        var target = CreateEntry("2B", "Target.");
        var store = new FakeGamebookStore(source, target);
        var starts = new TrackingStartEntryStore();
        var authoring = new EditorAuthoringService(store, starts);
        var editor = new EntryEditorViewModel(authoring, store);
        var viewModel = new MainWindowViewModel(store, editor);
        var dialogs = new ValidationWorkflowDialogService(source.Id, target.Id);
        var lifetime = new RecordingWindowOperationLifetime();
        var confirmation = new FakeDraftConfirmationService(UnsavedChangesDecision.Discard);
        var navigation = new EditorNavigationService(editor, confirmation);
        var window = new Gamebook.Editor.MainWindow(
            viewModel,
            dialogs,
            new Gamebook.Editor.UiOperationGuard(dialogs),
            lifetime,
            new GamebookDatabaseValidator(),
            new GamebookDatabaseCreator(),
            confirmation,
            navigation);
        await viewModel.SelectEntryAsync(source.Id, TestContext.Current.CancellationToken);
        editor.Prose = "Unsaved source.";

        var validateButton = window
            .GetLogicalDescendants()
            .OfType<Button>()
            .Single(button => button.Content is "Validate Gamebook");
        validateButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

        await lifetime.WaitForTrackedOperationAsync(TestContext.Current.CancellationToken);

        Assert.Equal([source.Id], starts.SavedStarts);
        Assert.Equal(1, dialogs.StartSelectionCalls);
        Assert.Equal(1, dialogs.ResultsCalls);
        Assert.Equal(1, confirmation.Calls);
        Assert.Equal(target.Id, viewModel.SelectedEntryId);
        Assert.Equal("Target.", editor.Prose);
    }

    private static Entry CreateEntry(string code, string prose) =>
        new(
            CreateEntryId("Act A", "Chapter 1", "Scene East", code),
            [new Paragraph(prose)],
            ImmutableArray<Choice>.Empty);

    private static EntryId CreateEntryId(string act, string chapter, string scene, string code) =>
        new(new ActId(act), new ChapterId(chapter), new SceneId(scene), new EntryCode(code));

    private sealed class TrackingStartEntryStore : IGamebookStartEntryStore
    {
        private Option<EntryId> configuredStart = Option<EntryId>.None();

        public List<EntryId> SavedStarts { get; } = [];

        public Task<Result<Option<EntryId>, ReaderError>> LoadStartEntry(CancellationToken ct) =>
            Task.FromResult(Result<Option<EntryId>, ReaderError>.Success(configuredStart));

        public Task<Result<Option<EntryId>, ReaderError>> SaveStartEntry(
            Option<EntryId> startEntryId,
            CancellationToken ct)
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

        public Task ShowErrorAsync(string message, CancellationToken ct) => Task.CompletedTask;

        public Task<EntryId?> SelectValidationStartEntryAsync(
            Window? owner,
            TargetPickerViewModel picker,
            CancellationToken ct)
        {
            StartSelectionCalls++;
            Assert.Contains(picker.FilteredTargets, option => option.EntryId == startEntryId);
            return Task.FromResult<EntryId?>(startEntryId);
        }

        public Task<EntryId?> ShowValidationResultsAsync(
            Window? owner,
            ValidationResultsViewModel results,
            CancellationToken ct)
        {
            ResultsCalls++;
            Assert.Contains(
                results.Results,
                result => result.Severity == ValidationSeverity.Info
                    && result.Code == "ending"
                    && result.EntryId == entryToOpen);
            return Task.FromResult<EntryId?>(entryToOpen);
        }
    }

    private sealed class FakeDraftConfirmationService(UnsavedChangesDecision decision)
        : IEditorDraftConfirmationService
    {
        public int Calls { get; private set; }

        public Task<bool> ConfirmDiscardDraftAsync(Window? owner, CancellationToken ct) =>
            Task.FromResult(false);

        public Task<UnsavedChangesDecision> ConfirmUnsavedChangesAsync(
            Window? owner,
            CancellationToken ct)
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

        public async Task WaitForTrackedOperationAsync(CancellationToken ct)
        {
            var operation = await trackedOperation.Task.WaitAsync(ct);
            await operation.WaitAsync(ct);
        }
    }
}
