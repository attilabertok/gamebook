using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using FluentAssertions;
using Gamebook.Application.Authoring.Entries;
using Gamebook.Desktop.Testing.Common.Editor;
using Gamebook.Domain.Entries;
using Gamebook.Editor.BookSelection;
using Gamebook.Editor.Dialogs;
using Gamebook.Editor.Drafts;
using Gamebook.Editor.Entries;
using Gamebook.Editor.Navigation;
using Gamebook.Editor.Preview;
using Gamebook.Editor.Workspace;
using IEditorWindowOperationLifetime = Gamebook.UI.Windowing.IWindowOperationLifetime;

namespace Gamebook.Desktop.Tests.Acceptance.Editor.Entries;

[Collection(nameof(AvaloniaTestCollection))]
public sealed class DeleteAndPreviewTests
{
    [AvaloniaFact]
    public async Task DeleteAsync_blocks_inbound_references_and_the_dialog_displays_and_opens_them()
    {
        var target = EditorTestSupport.CreateEntry("2A", "Target.");
        var source = EditorTestSupport.CreateEntry("1", "Source.");
        var reference = new EntryReference(source.Id, "Enter the library");
        var store = new FakeGamebookStore(target, source);
        store.SetInboundReferences(target.Id, reference);
        var editor = EditorTestSupport.CreateEditor(store);
        var window = new MainWindowViewModel(store, editor, EditorTestSupport.CreateCharacters(editor));
        await window.SelectEntryAsync(target.Id, TestContext.Current.CancellationToken);

        var result = await editor.DeleteAsync(TestContext.Current.CancellationToken);

        var blocked = EditorTestSupport.AssertFailure(result).Should().BeOfType<EntryHasInboundReferences>().Which;
        var dialog = new InboundReferencesDialog(blocked);
        var displayedReference = dialog.References.Should().ContainSingle().Which;
        displayedReference.SourceEntryDisplayText.Should().Be("Act A / Chapter 1 / Scene East / 1");
        displayedReference.ChoiceText.Should().Be("Enter the library");

        dialog.OpenReference(displayedReference);

        dialog.OpenedReferenceId.Should().Be(source.Id);
        store.DeletedEntries.Should().BeEmpty();
    }

    [AvaloniaFact]
    public async Task Preview_button_routes_a_target_intent_through_the_dirty_navigation_guard()
    {
        var source = EditorTestSupport.CreateEntry("2A", "Source.");
        var target = EditorTestSupport.CreateEntry("2B", "Target.");
        var store = new FakeGamebookStore(source, target);
        var editor = EditorTestSupport.CreateEditor(store);
        var viewModel = new MainWindowViewModel(store, editor, EditorTestSupport.CreateCharacters(editor));
        var confirmation = new FakeDraftConfirmationService(UnsavedChangesDecision.Discard);
        var navigation = new EditorNavigationService(editor, confirmation);
        var dialogs = new PreviewDialogService(target.Id);
        var window = new MainWindow(
            viewModel,
            dialogs,
            new UiOperationGuard(dialogs),
            new ImmediateWindowOperationLifetime(),
            EditorDatabaseSelectionWorkflow.CreateWindowFactory(new(), new()),
            confirmation,
            navigation);
        await viewModel.SelectEntryAsync(source.Id, TestContext.Current.CancellationToken);
        editor.Prose = "Unsaved source.";

        window
            .GetLogicalDescendants()
            .OfType<Button>()
            .Single(button => AutomationProperties.GetName(button) == "Preview entry")
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

        viewModel.SelectedEntryId.Should().Be(target.Id);
        editor.Prose.Should().Be("Target.");
        confirmation.Calls.Should().Be(1);
    }

    private sealed class PreviewDialogService(EntryId targetId) : IDialogService
    {
        public Task ShowErrorAsync(string message, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<EntryId?> ShowPreviewAsync(Window? owner, EntryPreview preview, CancellationToken cancellationToken = default) =>
            Task.FromResult<EntryId?>(targetId);
    }

    private sealed class FakeDraftConfirmationService(params UnsavedChangesDecision[] decisions)
        : IEditorDraftConfirmationService
    {
        private readonly Queue<UnsavedChangesDecision> decisions = new(decisions);

        public int Calls { get; private set; }

        public Task<bool> ConfirmDiscardDraftAsync(Window? owner, CancellationToken cancellationToken = default) =>
            Task.FromResult(false);

        public Task<UnsavedChangesDecision> ConfirmUnsavedChangesAsync(
            Window? owner,
            CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.FromResult(decisions.Dequeue());
        }
    }

    private sealed class ImmediateWindowOperationLifetime : IEditorWindowOperationLifetime
    {
        public CancellationToken OperationCancellationToken => CancellationToken.None;

        public bool IsShutdownRequested => false;

        public Task TrackAsync(Func<CancellationToken, Task> operation) =>
            operation(CancellationToken.None);

        public Task ShutdownAsync() => Task.CompletedTask;
    }
}
