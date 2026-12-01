using System.Collections.Immutable;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using FluentAssertions;
using Gamebook.Application.Authoring;
using Gamebook.Application.Authoring.Errors;
using Gamebook.Domain;
using Gamebook.Domain.Foundation;
using Gamebook.Domain.Ids;
using Gamebook.Editor.Services;
using Gamebook.Editor.ViewModels;
using Gamebook.Editor.Views;
using Gamebook.Infrastructure.Persistence;
using IEditorWindowOperationLifetime = Gamebook.UI.IWindowOperationLifetime;

namespace Gamebook.Desktop.Tests.Editor;

[Collection(nameof(AvaloniaTestCollection))]
public sealed class DeleteAndPreviewTests
{
    [Trait("Category", "Component")]
    [Fact]
    public async Task DeleteAsync_removes_an_unreferenced_current_entry()
    {
        var entry = EditorTestSupport.CreateEntry("2A", "Delete me.");
        var store = new FakeGamebookStore(entry);
        var editor = CreateEditor(store);
        var window = new MainWindowViewModel(store, editor, EditorTestSupport.CreateCharacters(editor));
        await window.SelectEntryAsync(entry.Id, TestContext.Current.CancellationToken);

        var result = await editor.DeleteAsync(TestContext.Current.CancellationToken);

        result.Match(static _ => true, static _ => false).Should().BeTrue();
        store.DeletedEntries.Should().Equal([entry.Id]);
        AssertFailure(await store.LoadEntry(entry.Id, TestContext.Current.CancellationToken)).Should().BeOfType<EntryDoesNotExist>();
    }

    [Trait("Category", "Acceptance")]
    [AvaloniaFact]
    public async Task DeleteAsync_blocks_inbound_references_and_the_dialog_displays_and_opens_them()
    {
        var target = EditorTestSupport.CreateEntry("2A", "Target.");
        var source = EditorTestSupport.CreateEntry("1", "Source.");
        var reference = new EntryReference(source.Id, "Enter the library");
        var store = new FakeGamebookStore(target, source);
        store.SetInboundReferences(target.Id, reference);
        var editor = CreateEditor(store);
        var window = new MainWindowViewModel(store, editor, EditorTestSupport.CreateCharacters(editor));
        await window.SelectEntryAsync(target.Id, TestContext.Current.CancellationToken);

        var result = await editor.DeleteAsync(TestContext.Current.CancellationToken);

        var blocked = AssertFailure(result).Should().BeOfType<EntryHasInboundReferences>().Which;
        var dialog = new InboundReferencesDialog(blocked);
        var displayedReference = dialog.References.Should().ContainSingle().Which;
        displayedReference.SourceEntryDisplayText.Should().Be("Act A / Chapter 1 / Scene East / 1");
        displayedReference.ChoiceText.Should().Be("Enter the library");

        dialog.OpenReference(displayedReference);

        dialog.OpenedReferenceId.Should().Be(source.Id);
        store.DeletedEntries.Should().BeEmpty();
    }

    [Trait("Category", "Component")]
    [Fact]
    public async Task DeleteAsync_blocks_the_configured_start_entry()
    {
        var start = EditorTestSupport.CreateEntry("2A", "Start.");
        var store = new FakeGamebookStore(start)
        {
            ConfiguredStartEntryId = start.Id,
        };
        var editor = CreateEditor(store);
        var window = new MainWindowViewModel(store, editor, EditorTestSupport.CreateCharacters(editor));
        await window.SelectEntryAsync(start.Id, TestContext.Current.CancellationToken);

        var result = await editor.DeleteAsync(TestContext.Current.CancellationToken);

        AssertFailure(result).Should().BeOfType<EntryIsConfiguredStart>().Which.Id.Should().Be(start.Id);
        store.DeletedEntries.Should().BeEmpty();
    }

    [Trait("Category", "Component")]
    [Fact]
    public async Task CreatePreview_uses_the_current_unsaved_paragraphs_and_choices()
    {
        var target = EditorTestSupport.CreateEntry("2B", "Target.");
        var source = EditorTestSupport.CreateEntry("2A", "Saved.");
        var store = new FakeGamebookStore(source, target);
        var editor = CreateEditor(store);
        var window = new MainWindowViewModel(store, editor, EditorTestSupport.CreateCharacters(editor));
        await window.SelectEntryAsync(source.Id, TestContext.Current.CancellationToken);
        editor.Prose = "First unsaved paragraph.\n\nSecond unsaved paragraph.";
        var choice = editor.AddChoice();
        choice.Text = "Open the door";
        editor.SetChoiceTarget(choice, target.Id);

        var preview = editor.CreatePreview();

        preview.Paragraphs.Should().Equal(["First unsaved paragraph.", "Second unsaved paragraph."]);
        var previewChoice = preview.Choices.Should().ContainSingle().Which;
        previewChoice.Text.Should().Be("Open the door");
        previewChoice.Target.Should().Be(target.Id);
        editor.IsDirty.Should().BeTrue();
    }

    [Trait("Category", "Acceptance")]
    [AvaloniaFact]
    public async Task Preview_button_routes_a_target_intent_through_the_dirty_navigation_guard()
    {
        var source = EditorTestSupport.CreateEntry("2A", "Source.");
        var target = EditorTestSupport.CreateEntry("2B", "Target.");
        var store = new FakeGamebookStore(source, target);
        var editor = CreateEditor(store);
        var viewModel = new MainWindowViewModel(store, editor, EditorTestSupport.CreateCharacters(editor));
        var confirmation = new FakeDraftConfirmationService(UnsavedChangesDecision.Discard);
        var navigation = new EditorNavigationService(editor, confirmation);
        var dialogs = new PreviewDialogService(target.Id);
        var window = new Gamebook.Editor.MainWindow(
            viewModel,
            dialogs,
            new Gamebook.Editor.UiOperationGuard(dialogs),
            new ImmediateWindowOperationLifetime(),
            Gamebook.Editor.EditorDatabaseSelectionWorkflow.CreateWindowFactory(new(), new()),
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

    private static EntryEditorViewModel CreateEditor(FakeGamebookStore store) =>
        new(new EditorAuthoringService(store, new FakeStartEntryStore()), store);

    private static EditorError AssertFailure<T>(Result<T, EditorError> result) =>
        result.Match(
            onSuccess: static _ => throw new Xunit.Sdk.XunitException("Expected failure."),
            onFailure: static error => error);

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
