using System.Collections.Immutable;
using Avalonia.Headless.XUnit;
using Gamebook.Application.Authoring;
using Gamebook.Domain;
using Gamebook.Editor;
using Gamebook.Editor.Services;
using Gamebook.Editor.ViewModels;
using Gamebook.Infrastructure.Persistence;
using IEditorWindowOperationLifetime = Gamebook.UI.IWindowOperationLifetime;

namespace Gamebook.Desktop.Tests.Editor;

[Collection(nameof(AvaloniaTestCollection))]
public sealed class ChoiceEditingTests
{
    [Fact]
    public void AddChoice_and_RemoveChoice_update_the_mutable_choice_drafts()
    {
        var editor = CreateEditor(new FakeGamebookStore());
        editor.NewEntry();

        var choice = editor.AddChoice();

        Assert.Single(editor.Choices);
        Assert.Same(choice, editor.Choices[0]);
        Assert.Equal(string.Empty, choice.Text);
        Assert.Null(choice.Target);
        Assert.True(editor.IsDirty);

        editor.RemoveChoice(choice);

        Assert.Empty(editor.Choices);
        Assert.False(editor.IsDirty);
    }

    [Fact]
    public void MoveChoiceUp_and_MoveChoiceDown_preserve_the_chosen_draft_order()
    {
        var editor = CreateEditor(new FakeGamebookStore());
        editor.NewEntry();
        var first = editor.AddChoice();
        first.Text = "First";
        var second = editor.AddChoice();
        second.Text = "Second";
        var third = editor.AddChoice();
        third.Text = "Third";

        editor.MoveChoiceUp(third);
        editor.MoveChoiceDown(first);

        Assert.Equal(["Third", "First", "Second"], editor.Choices.Select(choice => choice.Text).ToArray());
    }

    [Fact]
    public async Task SaveAsync_persists_choices_in_the_draft_order()
    {
        var firstTarget = CreateEntryId("Act A", "Chapter 1", "Scene East", "2B");
        var secondTarget = CreateEntryId("Act A", "Chapter 1", "Scene East", "2C");
        var store = new FakeGamebookStore();
        var editor = CreateEditor(store);
        editor.NewEntry();
        editor.Act = "Act A";
        editor.Chapter = "Chapter 1";
        editor.Scene = "Scene East";
        editor.Code = "2A";
        editor.Prose = "Text.";
        var first = editor.AddChoice();
        first.Text = "First";
        editor.SetChoiceTarget(first, firstTarget);
        var second = editor.AddChoice();
        second.Text = "Second";
        editor.SetChoiceTarget(second, secondTarget);
        editor.MoveChoiceUp(second);

        Assert.True(await editor.SaveAsync(TestContext.Current.CancellationToken));

        var saved = Assert.Single(store.SavedEntries);
        Assert.Equal(["Second", "First"], saved.Choices.Select(choice => choice.Text).ToArray());
        Assert.Equal([secondTarget, firstTarget], saved.Choices.Select(choice => choice.Target).ToArray());
    }

    [Fact]
    public void TargetPicker_filters_each_id_component_and_full_composite_id_case_insensitively()
    {
        var library = CreateEntryId("Act I", "Chapter 2", "Library", "4A");
        var courtyard = CreateEntryId("Prologue", "Chapter 3", "Courtyard", "7B");
        var picker = new TargetPickerViewModel([library, courtyard]);

        picker.SearchText = "cHaPtEr 2";
        Assert.Equal([library], picker.FilteredTargets.Select(option => option.EntryId).ToArray());

        picker.SearchText = "ACT I";
        Assert.Equal([library], picker.FilteredTargets.Select(option => option.EntryId).ToArray());

        picker.SearchText = "prologue / chapter 3 / courtyard / 7b";
        Assert.Equal([courtyard], picker.FilteredTargets.Select(option => option.EntryId).ToArray());

        picker.SearchText = "LIBRARY";
        Assert.Equal([library], picker.FilteredTargets.Select(option => option.EntryId).ToArray());

        picker.SearchText = "4a";
        Assert.Equal([library], picker.FilteredTargets.Select(option => option.EntryId).ToArray());
    }

    [Fact]
    public void Selecting_target_updates_the_choice_draft()
    {
        var editor = CreateEditor(new FakeGamebookStore());
        var target = CreateEntryId("Act A", "Chapter 1", "Scene East", "2B");
        editor.NewEntry();
        var choice = editor.AddChoice();
        var picker = new TargetPickerViewModel([target]);
        picker.SelectedTarget = Assert.Single(picker.FilteredTargets);

        editor.SetChoiceTarget(choice, picker.SelectedTarget!.EntryId);

        Assert.Equal(target, choice.Target);
        Assert.True(choice.HasTarget);
        Assert.True(editor.IsDirty);
    }

    [Fact]
    public void RequestTargetOpen_emits_a_choice_target_entry_id_intent_only_when_present()
    {
        var target = CreateEntryId("Act A", "Chapter 1", "Scene East", "2B");
        var editor = CreateEditor(new FakeGamebookStore());
        var choice = editor.AddChoice();
        EntryId? requestedTarget = null;
        editor.TargetOpenRequested += entryId => requestedTarget = entryId;

        editor.RequestTargetOpen(choice);

        Assert.Null(requestedTarget);

        editor.SetChoiceTarget(choice, target);
        editor.RequestTargetOpen(choice);

        Assert.Equal(target, requestedTarget);
    }

    [Fact]
    public void RequestTargetOpen_emits_a_preview_target_entry_id_intent_only_when_present()
    {
        var target = CreateEntryId("Act A", "Chapter 1", "Scene East", "2B");
        var editor = CreateEditor(new FakeGamebookStore());
        EntryId? requestedTarget = null;
        editor.TargetOpenRequested += entryId => requestedTarget = entryId;

        editor.RequestTargetOpen(new PreviewChoice("Continue", null));

        Assert.Null(requestedTarget);

        editor.RequestTargetOpen(new PreviewChoice("Continue", target));

        Assert.Equal(target, requestedTarget);
    }

    [AvaloniaFact]
    public async Task MainWindow_routes_a_choice_target_intent_through_the_dirty_navigation_guard()
    {
        var source = CreateEntry("2A", "Source.");
        var target = CreateEntry("2B", "Target.");
        var store = new FakeGamebookStore(source, target);
        var editor = CreateEditor(store);
        var viewModel = new MainWindowViewModel(store, editor);
        var confirmation = new FakeDraftConfirmationService(UnsavedChangesDecision.Discard);
        var navigation = new EditorNavigationService(editor, confirmation);
        var lifetime = new RecordingWindowOperationLifetime();
        var dialogs = new NoOpDialogService();
        _ = new Gamebook.Editor.MainWindow(
            viewModel,
            dialogs,
            new Gamebook.Editor.UiOperationGuard(dialogs),
            lifetime,
            new GamebookDatabaseValidator(),
            new GamebookDatabaseCreator(),
            confirmation,
            navigation);
        await viewModel.SelectEntryAsync(source.Id, TestContext.Current.CancellationToken);
        var choice = editor.AddChoice();
        editor.SetChoiceTarget(choice, target.Id);
        editor.Prose = "Unsaved.";

        editor.RequestTargetOpen(choice);
        await lifetime.WaitForTrackedOperationAsync(TestContext.Current.CancellationToken);

        Assert.Equal(target.Id, viewModel.SelectedEntryId);
        Assert.Equal("Target.", editor.Prose);
        Assert.Equal(1, confirmation.Calls);
    }

    [Fact]
    public async Task CreateMissingTargetAsync_immediately_persists_an_empty_placeholder_and_selects_it()
    {
        var store = new FakeGamebookStore();
        var editor = CreateEditor(store);
        editor.NewEntry();
        var choice = editor.AddChoice();
        var missingTarget = CreateEntryId("Act I", "Chapter 3", "Courtyard", "7B");

        Assert.True(await editor.CreateMissingTargetAsync(choice, missingTarget, TestContext.Current.CancellationToken));

        var persisted = await store.LoadEntry(missingTarget, TestContext.Current.CancellationToken);
        var placeholder = persisted.Match(
            onSuccess: static entry => entry,
            onFailure: error => throw new Xunit.Sdk.XunitException(error.ToString()));
        Assert.Equal(missingTarget, choice.Target);
        Assert.Empty(placeholder.Paragraphs);
        Assert.Empty(placeholder.Choices);
    }

    [Fact]
    public async Task Creating_a_missing_target_refreshes_to_an_empty_tree_entry()
    {
        var store = new FakeGamebookStore();
        var editor = CreateEditor(store);
        var viewModel = new MainWindowViewModel(store, editor);
        var target = CreateEntryId("Act I", "Chapter 3", "Courtyard", "7B");
        editor.NewEntry();
        var choice = editor.AddChoice();

        Assert.True(await editor.CreateMissingTargetAsync(choice, target, TestContext.Current.CancellationToken));
        await viewModel.RefreshTreeAsync(TestContext.Current.CancellationToken);

        var act = Assert.Single(viewModel.Acts);
        var chapter = Assert.Single(act.Children);
        var scene = Assert.Single(chapter.Children);
        var entry = Assert.Single(scene.Children);
        Assert.Equal(target, entry.EntryId);
        Assert.True(entry.IsPlaceholder);
    }

    private static EntryEditorViewModel CreateEditor(FakeGamebookStore store) =>
        new(new EditorAuthoringService(store, new FakeStartEntryStore()), store);

    private static Entry CreateEntry(string code, string prose) =>
        new(
            CreateEntryId("Act A", "Chapter 1", "Scene East", code),
            ImmutableArray.Create(new Paragraph(prose)),
            ImmutableArray<Choice>.Empty);

    private static EntryId CreateEntryId(string act, string chapter, string scene, string code) =>
        new(new ActId(act), new ChapterId(chapter), new SceneId(scene), new EntryCode(code));

    private sealed class FakeDraftConfirmationService(params UnsavedChangesDecision[] decisions)
        : IEditorDraftConfirmationService
    {
        private readonly Queue<UnsavedChangesDecision> decisions = new(decisions);

        public int Calls { get; private set; }

        public Task<bool> ConfirmDiscardDraftAsync(Avalonia.Controls.Window? owner, CancellationToken ct) =>
            Task.FromResult(false);

        public Task<UnsavedChangesDecision> ConfirmUnsavedChangesAsync(
            Avalonia.Controls.Window? owner,
            CancellationToken ct)
        {
            Calls++;
            return Task.FromResult(decisions.Dequeue());
        }
    }

    private sealed class NoOpDialogService : IDialogService
    {
        public Task ShowErrorAsync(string message, CancellationToken ct) => Task.CompletedTask;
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
