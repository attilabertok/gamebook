using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using FluentAssertions;
using Gamebook.Application.Authoring;
using Gamebook.Application.Authoring.Entries;
using Gamebook.Desktop.Testing.Common.Editor;
using Gamebook.Desktop.Testing.Common.Editor.StartingEntry;
using Gamebook.Domain.Entries;
using Gamebook.Editor.BookSelection;
using Gamebook.Editor.Dialogs;
using Gamebook.Editor.Drafts;
using Gamebook.Editor.Entries;
using Gamebook.Editor.Navigation;
using Gamebook.Editor.Workspace;
using Gamebook.UI.Dialogs;
using IEditorWindowOperationLifetime = Gamebook.UI.Windowing.IWindowOperationLifetime;

namespace Gamebook.Desktop.Tests.Acceptance.Editor.Entries;

[Collection(nameof(AvaloniaTestCollection))]
public sealed class EditorDeleteWorkflowTests
{
    [AvaloniaFact]
    public async Task Delete_menu_saves_a_dirty_entry_before_confirming_and_deleting()
    {
        var workflow = await CreateDirtyDeleteWorkflowAsync(UnsavedChangesDecision.Save);

        ClickDelete(workflow.Window);
        await workflow.Dialog.DeleteConfirmationRequested.WaitAsync(TestContext.Current.CancellationToken);

        workflow.Store.SavedEntries.Should().ContainSingle().Which.Paragraphs.Select(paragraph => paragraph.Text).Should().Equal(["Updated."]);
        workflow.Store.DeletedEntries.Should().BeEmpty();

        workflow.Dialog.CompleteDeleteConfirmation(ConfirmationResult.Confirmed);
        await workflow.Lifetime.WaitForTrackedOperationAsync(TestContext.Current.CancellationToken);

        workflow.Store.DeletedEntries.Should().Equal([workflow.Entry.Id]);
    }

    [AvaloniaFact]
    public async Task Delete_menu_discards_a_dirty_entry_before_confirming_and_deleting()
    {
        var workflow = await CreateDirtyDeleteWorkflowAsync(UnsavedChangesDecision.Discard);

        ClickDelete(workflow.Window);
        await workflow.Dialog.DeleteConfirmationRequested.WaitAsync(TestContext.Current.CancellationToken);

        workflow.Editor.Prose.Should().Be("Original.");
        workflow.Store.SavedEntries.Should().BeEmpty();
        workflow.Store.DeletedEntries.Should().BeEmpty();

        workflow.Dialog.CompleteDeleteConfirmation(ConfirmationResult.Confirmed);
        await workflow.Lifetime.WaitForTrackedOperationAsync(TestContext.Current.CancellationToken);

        workflow.Store.DeletedEntries.Should().Equal([workflow.Entry.Id]);
    }

    [AvaloniaFact]
    public async Task Delete_menu_keeps_a_dirty_entry_when_the_dirty_guard_is_cancelled()
    {
        var workflow = await CreateDirtyDeleteWorkflowAsync(UnsavedChangesDecision.Cancel);

        ClickDelete(workflow.Window);
        await workflow.Lifetime.WaitForTrackedOperationAsync(TestContext.Current.CancellationToken);

        workflow.DraftConfirmation.Calls.Should().Be(1);
        workflow.Dialog.DeleteConfirmationCalls.Should().Be(0);
        workflow.Editor.Prose.Should().Be("Updated.");
        workflow.Editor.IsDirty.Should().BeTrue();
        workflow.Store.SavedEntries.Should().BeEmpty();
        workflow.Store.DeletedEntries.Should().BeEmpty();
    }

    [AvaloniaFact]
    public async Task Delete_menu_does_not_delete_when_delete_confirmation_is_cancelled()
    {
        var entry = EditorTestSupport.CreateEntry("2A", "Original.");
        var workflow = await CreateDeleteWorkflowAsync(
            entry,
            new FakeDraftConfirmationService(UnsavedChangesDecision.Discard));

        ClickDelete(workflow.Window);
        await workflow.Dialog.DeleteConfirmationRequested.WaitAsync(TestContext.Current.CancellationToken);
        workflow.Dialog.CompleteDeleteConfirmation(ConfirmationResult.Cancelled);
        await workflow.Lifetime.WaitForTrackedOperationAsync(TestContext.Current.CancellationToken);

        workflow.Dialog.DeleteConfirmationCalls.Should().Be(1);
        workflow.Store.DeletedEntries.Should().BeEmpty();
        workflow.ViewModel.SelectedEntryId.Should().Be(entry.Id);
    }

    [AvaloniaFact]
    public async Task Inbound_reference_dialog_cancellation_does_not_navigate_away_from_the_blocked_entry()
    {
        var target = EditorTestSupport.CreateEntry("2A", "Target.");
        var source = EditorTestSupport.CreateEntry("2B", "Source.");
        var workflow = await CreateDeleteWorkflowAsync(
            target,
            new FakeDraftConfirmationService(UnsavedChangesDecision.Discard),
            source);
        workflow.Store.SetInboundReferences(target.Id, new EntryReference(source.Id, "Open source."));

        ClickDelete(workflow.Window);
        await workflow.Dialog.DeleteConfirmationRequested.WaitAsync(TestContext.Current.CancellationToken);
        workflow.Dialog.CompleteDeleteConfirmation(ConfirmationResult.Confirmed);
        await workflow.Lifetime.WaitForTrackedOperationAsync(TestContext.Current.CancellationToken);

        workflow.Dialog.InboundReferencesCalls.Should().Be(1);
        workflow.Store.DeletedEntries.Should().BeEmpty();
        workflow.ViewModel.SelectedEntryId.Should().Be(target.Id);
        workflow.Editor.Prose.Should().Be("Target.");
    }

    private static async Task<DeleteWorkflow> CreateDirtyDeleteWorkflowAsync(UnsavedChangesDecision decision)
    {
        var entry = EditorTestSupport.CreateEntry("2A", "Original.");
        var workflow = await CreateDeleteWorkflowAsync(entry, new FakeDraftConfirmationService(decision));
        workflow.Editor.Prose = "Updated.";
        return workflow;
    }

    private static async Task<DeleteWorkflow> CreateDeleteWorkflowAsync(
        Entry entry,
        FakeDraftConfirmationService draftConfirmation,
        params Entry[] additionalEntries)
    {
        var store = new FakeGamebookStore([entry, .. additionalEntries]);
        var editor = new EntryEditorViewModel(
            new EditorAuthoringService(store, new FakeStartEntryStore()),
            store);
        var viewModel = new MainWindowViewModel(store, editor, EditorTestSupport.CreateCharacters(editor));
        var dialog = new WorkflowDialogService();
        var lifetime = new RecordingWindowOperationLifetime();
        var navigation = new EditorNavigationService(editor, draftConfirmation);
        var window = new MainWindow(
            viewModel,
            dialog,
            new UiOperationGuard(dialog),
            lifetime,
            EditorDatabaseSelectionWorkflow.CreateWindowFactory(new(), new()),
            draftConfirmation,
            navigation);

        await viewModel.SelectEntryAsync(entry.Id, TestContext.Current.CancellationToken);

        return new DeleteWorkflow(
            entry,
            store,
            editor,
            viewModel,
            dialog,
            lifetime,
            draftConfirmation,
            window);
    }

    private static void ClickDelete(MainWindow window)
    {
        window.FindControl<Button>("DeleteEntryButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }

    private sealed record DeleteWorkflow(
        Entry Entry,
        FakeGamebookStore Store,
        EntryEditorViewModel Editor,
        MainWindowViewModel ViewModel,
        WorkflowDialogService Dialog,
        RecordingWindowOperationLifetime Lifetime,
        FakeDraftConfirmationService DraftConfirmation,
        MainWindow Window);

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

    private sealed class WorkflowDialogService : IDialogService
    {
        private readonly TaskCompletionSource deleteConfirmationRequested =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        private readonly TaskCompletionSource<bool> deleteConfirmation =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task DeleteConfirmationRequested => deleteConfirmationRequested.Task;

        public int DeleteConfirmationCalls { get; private set; }

        public int InboundReferencesCalls { get; private set; }

        public Task ShowErrorAsync(string message, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<bool> ConfirmDeleteEntryAsync(Window? owner, EntryId entryId, CancellationToken cancellationToken = default)
        {
            DeleteConfirmationCalls++;
            deleteConfirmationRequested.TrySetResult();
            return deleteConfirmation.Task;
        }

        public Task<EntryId?> ShowInboundReferencesAsync(
            Window? owner,
            EntryHasInboundReferences blocked,
            CancellationToken cancellationToken = default)
        {
            InboundReferencesCalls++;
            return Task.FromResult<EntryId?>(null);
        }

        public void CompleteDeleteConfirmation(ConfirmationResult decision) =>
            deleteConfirmation.TrySetResult(decision == ConfirmationResult.Confirmed);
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
