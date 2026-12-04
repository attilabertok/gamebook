using Avalonia.Headless.XUnit;
using FluentAssertions;
using Gamebook.Application.Authoring;
using Gamebook.Desktop.Testing.Common.Editor;
using Gamebook.Desktop.Testing.Common.Editor.StartingEntry;
using Gamebook.Domain.Entries;
using Gamebook.Editor.BookSelection;
using Gamebook.Editor.Dialogs;
using Gamebook.Editor.Drafts;
using Gamebook.Editor.Entries;
using Gamebook.Editor.Navigation;
using Gamebook.Editor.Preview;
using Gamebook.Editor.TargetSelection;
using Gamebook.Editor.Workspace;
using IEditorWindowOperationLifetime = Gamebook.UI.Windowing.IWindowOperationLifetime;

namespace Gamebook.Desktop.Tests.Component.Editor.Entries;

[Collection(nameof(AvaloniaTestCollection))]
public sealed class ChoiceEditingTests
{
    [Fact]
    public void AddChoice_and_RemoveChoice_update_the_mutable_choice_drafts()
    {
        var editor = CreateEditor(new FakeGamebookStore());
        editor.NewEntry();

        var choice = editor.AddChoice();

        editor.Choices.Should().ContainSingle();
        editor.Choices[0].Should().BeSameAs(choice);
        choice.Text.Should().Be(string.Empty);
        choice.Target.Should().BeNull();
        editor.IsDirty.Should().BeTrue();

        editor.RemoveChoice(choice);

        editor.Choices.Should().BeEmpty();
        editor.IsDirty.Should().BeFalse();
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

        editor.Choices.Select(choice => choice.Text).ToArray().Should().Equal(["Third", "First", "Second"]);
    }

    [Fact]
    public async Task SaveAsync_persists_choices_in_the_draft_order()
    {
        var firstTarget = EditorTestSupport.CreateEntryId("Act A", "Chapter 1", "Scene East", "2B");
        var secondTarget = EditorTestSupport.CreateEntryId("Act A", "Chapter 1", "Scene East", "2C");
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

        (await editor.SaveAsync(TestContext.Current.CancellationToken)).Should().BeTrue();

        var saved = store.SavedEntries.Should().ContainSingle().Which;
        saved.Choices.Select(choice => choice.Text).ToArray().Should().Equal(["Second", "First"]);
        saved.Choices.Select(choice => choice.Target).ToArray().Should().Equal([secondTarget, firstTarget]);
    }

    [Fact]
    public void TargetPicker_filters_each_id_component_and_full_composite_id_case_insensitively()
    {
        var library = EditorTestSupport.CreateEntryId("Act I", "Chapter 2", "Library", "4A");
        var courtyard = EditorTestSupport.CreateEntryId("Prologue", "Chapter 3", "Courtyard", "7B");
        var picker = new TargetPickerViewModel([library, courtyard]);

        picker.SearchText = "cHaPtEr 2";
        picker.FilteredTargets.Select(option => option.EntryId).ToArray().Should().Equal([library]);

        picker.SearchText = "ACT I";
        picker.FilteredTargets.Select(option => option.EntryId).ToArray().Should().Equal([library]);

        picker.SearchText = "prologue / chapter 3 / courtyard / 7b";
        picker.FilteredTargets.Select(option => option.EntryId).ToArray().Should().Equal([courtyard]);

        picker.SearchText = "LIBRARY";
        picker.FilteredTargets.Select(option => option.EntryId).ToArray().Should().Equal([library]);

        picker.SearchText = "4a";
        picker.FilteredTargets.Select(option => option.EntryId).ToArray().Should().Equal([library]);
    }

    [Fact]
    public void Selecting_target_updates_the_choice_draft()
    {
        var editor = CreateEditor(new FakeGamebookStore());
        var target = EditorTestSupport.CreateEntryId("Act A", "Chapter 1", "Scene East", "2B");
        editor.NewEntry();
        var choice = editor.AddChoice();
        var picker = new TargetPickerViewModel([target]);
        picker.SelectedTarget = picker.FilteredTargets.Should().ContainSingle().Which;

        editor.SetChoiceTarget(choice, picker.SelectedTarget!.EntryId);

        choice.Target.Should().Be(target);
        choice.HasTarget.Should().BeTrue();
        editor.IsDirty.Should().BeTrue();
    }

    [Fact]
    public void RequestTargetOpen_emits_a_choice_target_entry_id_intent_only_when_present()
    {
        var target = EditorTestSupport.CreateEntryId("Act A", "Chapter 1", "Scene East", "2B");
        var editor = CreateEditor(new FakeGamebookStore());
        var choice = editor.AddChoice();
        EntryId? requestedTarget = null;
        editor.TargetOpenRequested += entryId => requestedTarget = entryId;

        editor.RequestTargetOpen(choice);

        requestedTarget.Should().BeNull();

        editor.SetChoiceTarget(choice, target);
        editor.RequestTargetOpen(choice);

        requestedTarget.Should().Be(target);
    }

    [Fact]
    public void RequestTargetOpen_emits_a_preview_target_entry_id_intent_only_when_present()
    {
        var target = EditorTestSupport.CreateEntryId("Act A", "Chapter 1", "Scene East", "2B");
        var editor = CreateEditor(new FakeGamebookStore());
        EntryId? requestedTarget = null;
        editor.TargetOpenRequested += entryId => requestedTarget = entryId;

        editor.RequestTargetOpen(new PreviewChoice("Continue", null));

        requestedTarget.Should().BeNull();

        editor.RequestTargetOpen(new PreviewChoice("Continue", target));

        requestedTarget.Should().Be(target);
    }

    [AvaloniaFact]
    public async Task MainWindow_routes_a_choice_target_intent_through_the_dirty_navigation_guard()
    {
        var source = EditorTestSupport.CreateEntry("2A", "Source.");
        var target = EditorTestSupport.CreateEntry("2B", "Target.");
        var store = new FakeGamebookStore(source, target);
        var editor = CreateEditor(store);
        var viewModel = new MainWindowViewModel(store, editor, EditorTestSupport.CreateCharacters(editor));
        var confirmation = new FakeDraftConfirmationService(UnsavedChangesDecision.Discard);
        var navigation = new EditorNavigationService(editor, confirmation);
        var lifetime = new RecordingWindowOperationLifetime();
        var dialogs = new NoOpDialogService();
        _ = new MainWindow(
            viewModel,
            dialogs,
            new UiOperationGuard(dialogs),
            lifetime,
            EditorDatabaseSelectionWorkflow.CreateWindowFactory(new(), new()),
            confirmation,
            navigation);
        await viewModel.SelectEntryAsync(source.Id, TestContext.Current.CancellationToken);
        var choice = editor.AddChoice();
        editor.SetChoiceTarget(choice, target.Id);
        editor.Prose = "Unsaved.";

        editor.RequestTargetOpen(choice);
        await lifetime.WaitForTrackedOperationAsync(TestContext.Current.CancellationToken);

        viewModel.SelectedEntryId.Should().Be(target.Id);
        editor.Prose.Should().Be("Target.");
        confirmation.Calls.Should().Be(1);
    }

    [Fact]
    public async Task CreateMissingTargetAsync_immediately_persists_an_empty_placeholder_and_selects_it()
    {
        var store = new FakeGamebookStore();
        var editor = CreateEditor(store);
        editor.NewEntry();
        var choice = editor.AddChoice();
        var missingTarget = EditorTestSupport.CreateEntryId("Act I", "Chapter 3", "Courtyard", "7B");

        (await editor.CreateMissingTargetAsync(choice, missingTarget, TestContext.Current.CancellationToken)).Should().BeTrue();

        var persisted = await store.LoadEntry(missingTarget, TestContext.Current.CancellationToken);
        var placeholder = persisted.Match(
            onSuccess: static entry => entry,
            onFailure: error => throw new Xunit.Sdk.XunitException(error.ToString()));
        choice.Target.Should().Be(missingTarget);
        placeholder.Paragraphs.Should().BeEmpty();
        placeholder.Choices.Should().BeEmpty();
    }

    [Fact]
    public async Task Creating_a_missing_target_refreshes_to_an_empty_tree_entry()
    {
        var store = new FakeGamebookStore();
        var editor = CreateEditor(store);
        var viewModel = new MainWindowViewModel(store, editor, EditorTestSupport.CreateCharacters(editor));
        var target = EditorTestSupport.CreateEntryId("Act I", "Chapter 3", "Courtyard", "7B");
        editor.NewEntry();
        var choice = editor.AddChoice();

        (await editor.CreateMissingTargetAsync(choice, target, TestContext.Current.CancellationToken)).Should().BeTrue();
        await viewModel.RefreshTreeAsync(TestContext.Current.CancellationToken);

        var act = viewModel.Acts.Should().ContainSingle().Which;
        var chapter = act.Children.Should().ContainSingle().Which;
        var scene = chapter.Children.Should().ContainSingle().Which;
        var entry = scene.Children.Should().ContainSingle().Which;
        entry.EntryId.Should().Be(target);
        entry.IsPlaceholder.Should().BeTrue();
    }

    private static EntryEditorViewModel CreateEditor(FakeGamebookStore store) =>
        new(new EditorAuthoringService(store, new FakeStartEntryStore()), store);

    private sealed class FakeDraftConfirmationService(params UnsavedChangesDecision[] decisions)
        : IEditorDraftConfirmationService
    {
        private readonly Queue<UnsavedChangesDecision> decisions = new(decisions);

        public int Calls { get; private set; }

        public Task<bool> ConfirmDiscardDraftAsync(Avalonia.Controls.Window? owner, CancellationToken cancellationToken = default) =>
            Task.FromResult(false);

        public Task<UnsavedChangesDecision> ConfirmUnsavedChangesAsync(
            Avalonia.Controls.Window? owner,
            CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.FromResult(decisions.Dequeue());
        }
    }

    private sealed class NoOpDialogService : IDialogService
    {
        public Task ShowErrorAsync(string message, CancellationToken cancellationToken = default) => Task.CompletedTask;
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
