using System.Collections.Immutable;
using Avalonia.Headless.XUnit;
using Gamebook.Application.Authoring;
using Gamebook.Domain;
using Gamebook.Editor.Services;
using Gamebook.Editor.ViewModels;
using Gamebook.Editor.Views;

namespace Gamebook.Desktop.Tests.Editor;

public sealed class DeleteAndPreviewTests
{
    [Fact]
    public async Task DeleteAsync_removes_an_unreferenced_current_entry()
    {
        var entry = CreateEntry("2A", "Delete me.");
        var store = new FakeGamebookStore(entry);
        var editor = CreateEditor(store);
        var window = new MainWindowViewModel(store, editor);
        await window.SelectEntryAsync(entry.Id, TestContext.Current.CancellationToken);

        var result = await editor.DeleteAsync(TestContext.Current.CancellationToken);

        Assert.True(result.Match(static _ => true, static _ => false));
        Assert.Equal([entry.Id], store.DeletedEntries);
        Assert.IsType<EntryDoesNotExist>(
            AssertFailure(await store.LoadEntry(entry.Id, TestContext.Current.CancellationToken)));
    }

    [AvaloniaFact]
    public async Task DeleteAsync_blocks_inbound_references_and_the_dialog_displays_and_opens_them()
    {
        var target = CreateEntry("2A", "Target.");
        var source = CreateEntry("1", "Source.");
        var reference = new EntryReference(source.Id, "Enter the library");
        var store = new FakeGamebookStore(target, source);
        store.SetInboundReferences(target.Id, reference);
        var editor = CreateEditor(store);
        var window = new MainWindowViewModel(store, editor);
        await window.SelectEntryAsync(target.Id, TestContext.Current.CancellationToken);

        var result = await editor.DeleteAsync(TestContext.Current.CancellationToken);

        var blocked = Assert.IsType<EntryHasInboundReferences>(AssertFailure(result));
        var dialog = new InboundReferencesDialog(target.Id, blocked.References);
        var displayedReference = Assert.Single(dialog.References);
        Assert.Equal("Act A / Chapter 1 / Scene East / 1", displayedReference.SourceEntryDisplayText);
        Assert.Equal("Enter the library", displayedReference.ChoiceText);

        dialog.OpenReference(displayedReference);

        Assert.Equal(source.Id, dialog.OpenedReferenceId);
        Assert.Empty(store.DeletedEntries);
    }

    [Fact]
    public async Task DeleteAsync_blocks_the_configured_start_entry()
    {
        var start = CreateEntry("2A", "Start.");
        var store = new FakeGamebookStore(start)
        {
            ConfiguredStartEntryId = start.Id
        };
        var editor = CreateEditor(store);
        var window = new MainWindowViewModel(store, editor);
        await window.SelectEntryAsync(start.Id, TestContext.Current.CancellationToken);

        var result = await editor.DeleteAsync(TestContext.Current.CancellationToken);

        Assert.Equal(start.Id, Assert.IsType<EntryIsConfiguredStart>(AssertFailure(result)).Id);
        Assert.Empty(store.DeletedEntries);
    }

    [Fact]
    public async Task CreatePreview_uses_the_current_unsaved_paragraphs_and_choices()
    {
        var target = CreateEntry("2B", "Target.");
        var source = CreateEntry("2A", "Saved.");
        var store = new FakeGamebookStore(source, target);
        var editor = CreateEditor(store);
        var window = new MainWindowViewModel(store, editor);
        await window.SelectEntryAsync(source.Id, TestContext.Current.CancellationToken);
        editor.Prose = "First unsaved paragraph.\n\nSecond unsaved paragraph.";
        var choice = editor.AddChoice();
        choice.Text = "Open the door";
        editor.SetChoiceTarget(choice, target.Id);

        var preview = editor.CreatePreview();

        Assert.Equal(
            ["First unsaved paragraph.", "Second unsaved paragraph."],
            preview.Paragraphs);
        var previewChoice = Assert.Single(preview.Choices);
        Assert.Equal("Open the door", previewChoice.Text);
        Assert.Equal(target.Id, previewChoice.Target);
        Assert.True(editor.IsDirty);
    }

    [Fact]
    public async Task OpenPreviewChoiceAsync_navigates_through_the_dirty_guard()
    {
        var source = CreateEntry("2A", "Source.");
        var target = CreateEntry("2B", "Target.");
        var store = new FakeGamebookStore(source, target);
        var editor = CreateEditor(store);
        var window = new MainWindowViewModel(store, editor);
        var confirmation = new FakeDraftConfirmationService(UnsavedChangesDecision.Discard);
        var navigation = new EditorNavigationService(editor, confirmation);
        await window.SelectEntryAsync(source.Id, TestContext.Current.CancellationToken);
        editor.Prose = "Unsaved source.";
        var choice = editor.AddChoice();
        choice.Text = "Continue";
        editor.SetChoiceTarget(choice, target.Id);
        var previewChoice = Assert.Single(editor.CreatePreview().Choices);

        var opened = await editor.OpenPreviewChoiceAsync(
            previewChoice,
            navigation,
            (id, ct) => window.SelectEntryAsync(id, ct),
            window.SaveAsync,
            owner: null,
            TestContext.Current.CancellationToken);

        Assert.True(opened);
        Assert.Equal(target.Id, window.SelectedEntryId);
        Assert.Equal("Target.", editor.Prose);
        Assert.Equal(1, confirmation.Calls);
    }

    private static EntryEditorViewModel CreateEditor(FakeGamebookStore store) =>
        new(new EditorAuthoringService(store, new FakeStartEntryStore()), store);

    private static Entry CreateEntry(string code, string prose) =>
        new(
            new EntryId(
                new ActId("Act A"),
                new ChapterId("Chapter 1"),
                new SceneId("Scene East"),
                new EntryCode(code)),
            ImmutableArray.Create(new Paragraph(prose)),
            ImmutableArray<Choice>.Empty);

    private static EditorError AssertFailure<T>(Result<T, EditorError> result) =>
        result.Match(
            onSuccess: static _ => throw new Xunit.Sdk.XunitException("Expected failure."),
            onFailure: static error => error);

    private sealed class FakeDraftConfirmationService(params UnsavedChangesDecision[] decisions)
        : IEditorDraftConfirmationService
    {
        private readonly Queue<UnsavedChangesDecision> _decisions = new(decisions);

        public int Calls { get; private set; }

        public Task<bool> ConfirmDiscardDraftAsync(Avalonia.Controls.Window? owner, CancellationToken ct) =>
            Task.FromResult(false);

        public Task<UnsavedChangesDecision> ConfirmUnsavedChangesAsync(
            Avalonia.Controls.Window? owner,
            CancellationToken ct)
        {
            Calls++;
            return Task.FromResult(_decisions.Dequeue());
        }
    }
}
