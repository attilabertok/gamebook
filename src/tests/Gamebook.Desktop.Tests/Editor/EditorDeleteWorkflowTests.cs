using System.Collections.Immutable;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using FluentAssertions;
using Gamebook.Application.Authoring;
using Gamebook.Domain;
using Gamebook.Domain.Ids;
using Gamebook.Editor.Services;
using Gamebook.Editor.ViewModels;
using Gamebook.Infrastructure.Persistence;
using IEditorWindowOperationLifetime = Gamebook.UI.IWindowOperationLifetime;

namespace Gamebook.Desktop.Tests.Editor;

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

        workflow.Dialog.CompleteDeleteConfirmation(true);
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

        workflow.Dialog.CompleteDeleteConfirmation(true);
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
        var entry = CreateEntry("2A", "Original.");
        var workflow = await CreateDeleteWorkflowAsync(
            entry,
            new FakeDraftConfirmationService(UnsavedChangesDecision.Discard));

        ClickDelete(workflow.Window);
        await workflow.Dialog.DeleteConfirmationRequested.WaitAsync(TestContext.Current.CancellationToken);
        workflow.Dialog.CompleteDeleteConfirmation(false);
        await workflow.Lifetime.WaitForTrackedOperationAsync(TestContext.Current.CancellationToken);

        workflow.Dialog.DeleteConfirmationCalls.Should().Be(1);
        workflow.Store.DeletedEntries.Should().BeEmpty();
        workflow.ViewModel.SelectedEntryId.Should().Be(entry.Id);
    }

    [AvaloniaFact]
    public async Task Inbound_reference_dialog_cancellation_does_not_navigate_away_from_the_blocked_entry()
    {
        var target = CreateEntry("2A", "Target.");
        var source = CreateEntry("2B", "Source.");
        var workflow = await CreateDeleteWorkflowAsync(
            target,
            new FakeDraftConfirmationService(UnsavedChangesDecision.Discard),
            source);
        workflow.Store.SetInboundReferences(target.Id, new EntryReference(source.Id, "Open source."));

        ClickDelete(workflow.Window);
        await workflow.Dialog.DeleteConfirmationRequested.WaitAsync(TestContext.Current.CancellationToken);
        workflow.Dialog.CompleteDeleteConfirmation(true);
        await workflow.Lifetime.WaitForTrackedOperationAsync(TestContext.Current.CancellationToken);

        workflow.Dialog.InboundReferencesCalls.Should().Be(1);
        workflow.Store.DeletedEntries.Should().BeEmpty();
        workflow.ViewModel.SelectedEntryId.Should().Be(target.Id);
        workflow.Editor.Prose.Should().Be("Target.");
    }

    private static async Task<DeleteWorkflow> CreateDirtyDeleteWorkflowAsync(UnsavedChangesDecision decision)
    {
        var entry = CreateEntry("2A", "Original.");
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
        var window = new Gamebook.Editor.MainWindow(
            viewModel,
            dialog,
            new Gamebook.Editor.UiOperationGuard(dialog),
            lifetime,
            new GamebookDatabaseUpgradeService(),
            new GamebookDatabaseCreator(),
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

    private static void ClickDelete(Gamebook.Editor.MainWindow window)
    {
        var entryActions = window.FindControl<Button>("EntryActionsButton")!;
        var deleteItem = ((MenuFlyout)entryActions.Flyout!).Items.OfType<MenuItem>()
            .Single(item => AutomationProperties.GetName(item) == "Delete entry");

        deleteItem.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
    }

    private static Entry CreateEntry(string code, string prose) =>
        new(
            new EntryId(
                new ActId("Act A"),
                new ChapterId("Chapter 1"),
                new SceneId("Scene East"),
                new EntryCode(code)),
            [new Paragraph(prose)],
            []);

    private sealed record DeleteWorkflow(
        Entry Entry,
        FakeGamebookStore Store,
        EntryEditorViewModel Editor,
        MainWindowViewModel ViewModel,
        WorkflowDialogService Dialog,
        RecordingWindowOperationLifetime Lifetime,
        FakeDraftConfirmationService DraftConfirmation,
        Gamebook.Editor.MainWindow Window);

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

    private sealed class WorkflowDialogService : IDialogService
    {
        private readonly TaskCompletionSource deleteConfirmationRequested =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        private readonly TaskCompletionSource<bool> deleteConfirmation =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task DeleteConfirmationRequested => deleteConfirmationRequested.Task;

        public int DeleteConfirmationCalls { get; private set; }

        public int InboundReferencesCalls { get; private set; }

        public Task ShowErrorAsync(string message, CancellationToken ct) =>
            Task.CompletedTask;

        public Task<bool> ConfirmDeleteEntryAsync(Window? owner, EntryId entryId, CancellationToken ct)
        {
            DeleteConfirmationCalls++;
            deleteConfirmationRequested.TrySetResult();
            return deleteConfirmation.Task;
        }

        public Task<EntryId?> ShowInboundReferencesAsync(
            Window? owner,
            EntryId targetEntryId,
            ImmutableArray<EntryReference> references,
            CancellationToken ct)
        {
            InboundReferencesCalls++;
            return Task.FromResult<EntryId?>(null);
        }

        public void CompleteDeleteConfirmation(bool confirmed) =>
            deleteConfirmation.TrySetResult(confirmed);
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
