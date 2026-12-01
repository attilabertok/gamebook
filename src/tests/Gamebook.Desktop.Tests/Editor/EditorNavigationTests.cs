using FluentAssertions;
using Gamebook.Application.Authoring;
using Gamebook.Application.Authoring.Errors;
using Gamebook.Domain;
using Gamebook.Domain.Foundation;
using Gamebook.Domain.Ids;
using Gamebook.Editor.Services;
using Gamebook.Editor.ViewModels;

namespace Gamebook.Desktop.Tests.Editor;

public sealed class EditorNavigationTests
{
    [Trait("Category", "Unit")]
    [Fact]
    public void IsDirty_compares_the_current_draft_to_its_snapshot()
    {
        var editor = CreateEditor(new FakeGamebookStore());

        editor.NewEntry();
        editor.Prose = "Draft prose.";

        editor.IsDirty.Should().BeTrue();

        editor.Prose = string.Empty;

        editor.IsDirty.Should().BeFalse();
    }

    [Trait("Category", "Acceptance")]
    [Fact]
    public async Task Tree_selection_saves_a_dirty_draft_before_loading_the_target()
    {
        var first = EditorTestSupport.CreateEntry("2A", "Original.");
        var second = EditorTestSupport.CreateEntry("2B", "Second.");
        var store = new FakeGamebookStore(first, second);
        var editor = CreateEditor(store);
        var viewModel = new MainWindowViewModel(store, editor, EditorTestSupport.CreateCharacters(editor));
        var confirmation = new FakeDraftConfirmationService(UnsavedChangesDecision.Save);
        var navigation = new EditorNavigationService(editor, confirmation);
        await viewModel.SelectEntryAsync(first.Id, TestContext.Current.CancellationToken);
        editor.Prose = "Updated.";

        var navigated = await navigation.NavigateToAsync(
            second.Id,
            new EditorNavigationContext(LoadWith(viewModel), viewModel.SaveAsync, null),
            TestContext.Current.CancellationToken);

        navigated.Should().BeTrue();
        viewModel.SelectedEntryId.Should().Be(second.Id);
        editor.Prose.Should().Be("Second.");
        store.SavedEntries.Should().ContainSingle().Which.Paragraphs.Select(paragraph => paragraph.Text).Should().Equal(["Updated."]);
        confirmation.Calls.Should().Be(1);
    }

    [Trait("Category", "Acceptance")]
    [Fact]
    public async Task Tree_selection_keeps_the_dirty_draft_when_its_save_fails()
    {
        var first = EditorTestSupport.CreateEntry("2A", "Original.");
        var second = EditorTestSupport.CreateEntry("2B", "Second.");
        var store = new FakeGamebookStore(first, second)
        {
            SaveResult = Result<Unit, EditorError>.Failure(new EditorDatabaseFailure("disk is locked")),
        };
        var editor = CreateEditor(store);
        var viewModel = new MainWindowViewModel(store, editor, EditorTestSupport.CreateCharacters(editor));
        var navigation = new EditorNavigationService(
            editor,
            new FakeDraftConfirmationService(UnsavedChangesDecision.Save));
        await viewModel.SelectEntryAsync(first.Id, TestContext.Current.CancellationToken);
        editor.Prose = "Updated.";

        var navigated = await navigation.NavigateToAsync(
            second.Id,
            new EditorNavigationContext(LoadWith(viewModel), viewModel.SaveAsync, null),
            TestContext.Current.CancellationToken);

        navigated.Should().BeFalse();
        viewModel.SelectedEntryId.Should().Be(first.Id);
        editor.Prose.Should().Be("Updated.");
        editor.IsDirty.Should().BeTrue();
    }

    [Trait("Category", "Acceptance")]
    [Fact]
    public async Task Tree_selection_discards_the_dirty_draft_before_loading_the_target()
    {
        var first = EditorTestSupport.CreateEntry("2A", "Original.");
        var second = EditorTestSupport.CreateEntry("2B", "Second.");
        var store = new FakeGamebookStore(first, second);
        var editor = CreateEditor(store);
        var viewModel = new MainWindowViewModel(store, editor, EditorTestSupport.CreateCharacters(editor));
        var navigation = new EditorNavigationService(
            editor,
            new FakeDraftConfirmationService(UnsavedChangesDecision.Discard));
        await viewModel.SelectEntryAsync(first.Id, TestContext.Current.CancellationToken);
        editor.Prose = "Unsaved.";

        var navigated = await navigation.NavigateToAsync(
            second.Id,
            new EditorNavigationContext(LoadWith(viewModel), viewModel.SaveAsync, null),
            TestContext.Current.CancellationToken);

        navigated.Should().BeTrue();
        viewModel.SelectedEntryId.Should().Be(second.Id);
        editor.Prose.Should().Be("Second.");
        editor.IsDirty.Should().BeFalse();
        store.SavedEntries.Should().BeEmpty();
    }

    [Trait("Category", "Acceptance")]
    [Fact]
    public async Task Tree_selection_rejects_late_edits_until_a_delayed_load_completes()
    {
        var first = EditorTestSupport.CreateEntry("2A", "Original.");
        var second = EditorTestSupport.CreateEntry("2B", "Second.");
        var store = new FakeGamebookStore(first, second);
        store.DelayLoad(second.Id);
        var editor = CreateEditor(store);
        var viewModel = new MainWindowViewModel(store, editor, EditorTestSupport.CreateCharacters(editor));
        var navigation = new EditorNavigationService(
            editor,
            new FakeDraftConfirmationService(UnsavedChangesDecision.Discard));
        await viewModel.SelectEntryAsync(first.Id, TestContext.Current.CancellationToken);
        editor.Prose = "Unsaved.";

        var navigationTask = navigation.NavigateToAsync(
            second.Id,
            new EditorNavigationContext(LoadWith(viewModel), viewModel.SaveAsync, null),
            TestContext.Current.CancellationToken);
        await store.WaitForDelayedLoadToStartAsync(TestContext.Current.CancellationToken);

        editor.Prose = "Late edit.";

        editor.Prose.Should().Be("Unsaved.");

        store.ReleaseDelayedLoad();

        (await navigationTask).Should().BeTrue();
        viewModel.SelectedEntryId.Should().Be(second.Id);
        editor.Prose.Should().Be("Second.");
        editor.IsDirty.Should().BeFalse();
    }

    [Trait("Category", "Acceptance")]
    [Fact]
    public async Task Tree_selection_cancels_without_replacing_the_dirty_draft()
    {
        var first = EditorTestSupport.CreateEntry("2A", "Original.");
        var second = EditorTestSupport.CreateEntry("2B", "Second.");
        var store = new FakeGamebookStore(first, second);
        var editor = CreateEditor(store);
        var viewModel = new MainWindowViewModel(store, editor, EditorTestSupport.CreateCharacters(editor));
        var navigation = new EditorNavigationService(
            editor,
            new FakeDraftConfirmationService(UnsavedChangesDecision.Cancel));
        await viewModel.SelectEntryAsync(first.Id, TestContext.Current.CancellationToken);
        editor.Prose = "Unsaved.";

        var navigated = await navigation.NavigateToAsync(
            second.Id,
            new EditorNavigationContext(LoadWith(viewModel), viewModel.SaveAsync, null),
            TestContext.Current.CancellationToken);

        navigated.Should().BeFalse();
        viewModel.SelectedEntryId.Should().Be(first.Id);
        editor.Prose.Should().Be("Unsaved.");
        editor.IsDirty.Should().BeTrue();
        store.SavedEntries.Should().BeEmpty();
    }

    [Trait("Category", "Acceptance")]
    [Fact]
    public async Task New_entry_discards_the_dirty_draft_only_after_confirmation()
    {
        var first = EditorTestSupport.CreateEntry("2A", "Original.");
        var store = new FakeGamebookStore(first);
        var editor = CreateEditor(store);
        var viewModel = new MainWindowViewModel(store, editor, EditorTestSupport.CreateCharacters(editor));
        var navigation = new EditorNavigationService(
            editor,
            new FakeDraftConfirmationService(UnsavedChangesDecision.Discard));
        await viewModel.SelectEntryAsync(first.Id, TestContext.Current.CancellationToken);
        editor.Prose = "Unsaved.";

        var created = await navigation.CreateNewEntryAsync(
            _ =>
            {
                viewModel.NewEntry();
                return Task.FromResult(true);
            },
            new EditorDraftContext(viewModel.SaveAsync, null),
            TestContext.Current.CancellationToken);

        created.Should().BeTrue();
        viewModel.SelectedEntryId.Should().BeNull();
        editor.IsDirty.Should().BeFalse();
        editor.Prose.Should().Be(string.Empty);
    }

    [Trait("Category", "Acceptance")]
    [Fact]
    public async Task New_entry_saves_the_dirty_draft_before_creating_a_new_entry()
    {
        var first = EditorTestSupport.CreateEntry("2A", "Original.");
        var store = new FakeGamebookStore(first);
        var editor = CreateEditor(store);
        var viewModel = new MainWindowViewModel(store, editor, EditorTestSupport.CreateCharacters(editor));
        var navigation = new EditorNavigationService(
            editor,
            new FakeDraftConfirmationService(UnsavedChangesDecision.Save));
        await viewModel.SelectEntryAsync(first.Id, TestContext.Current.CancellationToken);
        editor.Prose = "Updated.";

        var created = await navigation.CreateNewEntryAsync(
            _ =>
            {
                viewModel.NewEntry();
                return Task.FromResult(true);
            },
            new EditorDraftContext(viewModel.SaveAsync, null),
            TestContext.Current.CancellationToken);

        created.Should().BeTrue();
        viewModel.SelectedEntryId.Should().BeNull();
        editor.IsDirty.Should().BeFalse();
        store.SavedEntries.Should().ContainSingle().Which.Paragraphs.Select(paragraph => paragraph.Text).Should().Equal(["Updated."]);
    }

    [Trait("Category", "Acceptance")]
    [Fact]
    public async Task New_entry_keeps_the_dirty_draft_when_its_save_fails()
    {
        var first = EditorTestSupport.CreateEntry("2A", "Original.");
        var store = new FakeGamebookStore(first)
        {
            SaveResult = Result<Unit, EditorError>.Failure(new EditorDatabaseFailure("disk is locked")),
        };
        var editor = CreateEditor(store);
        var viewModel = new MainWindowViewModel(store, editor, EditorTestSupport.CreateCharacters(editor));
        var navigation = new EditorNavigationService(
            editor,
            new FakeDraftConfirmationService(UnsavedChangesDecision.Save));
        await viewModel.SelectEntryAsync(first.Id, TestContext.Current.CancellationToken);
        editor.Prose = "Updated.";

        var created = await navigation.CreateNewEntryAsync(
            _ =>
            {
                viewModel.NewEntry();
                return Task.FromResult(true);
            },
            new EditorDraftContext(viewModel.SaveAsync, null),
            TestContext.Current.CancellationToken);

        created.Should().BeFalse();
        viewModel.SelectedEntryId.Should().Be(first.Id);
        editor.Prose.Should().Be("Updated.");
        editor.IsDirty.Should().BeTrue();
    }

    [Trait("Category", "Acceptance")]
    [Fact]
    public async Task New_entry_cancels_without_replacing_the_dirty_draft()
    {
        var first = EditorTestSupport.CreateEntry("2A", "Original.");
        var store = new FakeGamebookStore(first);
        var editor = CreateEditor(store);
        var viewModel = new MainWindowViewModel(store, editor, EditorTestSupport.CreateCharacters(editor));
        var navigation = new EditorNavigationService(
            editor,
            new FakeDraftConfirmationService(UnsavedChangesDecision.Cancel));
        await viewModel.SelectEntryAsync(first.Id, TestContext.Current.CancellationToken);
        editor.Prose = "Unsaved.";
        var created = false;

        var navigated = await navigation.CreateNewEntryAsync(
            _ =>
            {
                created = true;
                viewModel.NewEntry();
                return Task.FromResult(true);
            },
            new EditorDraftContext(viewModel.SaveAsync, null),
            TestContext.Current.CancellationToken);

        navigated.Should().BeFalse();
        created.Should().BeFalse();
        viewModel.SelectedEntryId.Should().Be(first.Id);
        editor.Prose.Should().Be("Unsaved.");
        editor.IsDirty.Should().BeTrue();
        store.SavedEntries.Should().BeEmpty();
    }

    [Trait("Category", "Acceptance")]
    [Fact]
    public async Task Reload_saves_the_dirty_draft_before_reloading()
    {
        var first = EditorTestSupport.CreateEntry("2A", "Original.");
        var store = new FakeGamebookStore(first);
        var editor = CreateEditor(store);
        var viewModel = new MainWindowViewModel(store, editor, EditorTestSupport.CreateCharacters(editor));
        var navigation = new EditorNavigationService(
            editor,
            new FakeDraftConfirmationService(UnsavedChangesDecision.Save));
        await viewModel.SelectEntryAsync(first.Id, TestContext.Current.CancellationToken);
        editor.Prose = "Updated.";
        var reloadCalls = 0;

        var reloaded = await navigation.ReloadAsync(
            _ =>
            {
                reloadCalls++;
                return Task.FromResult(true);
            },
            new EditorDraftContext(viewModel.SaveAsync, null),
            TestContext.Current.CancellationToken);

        reloaded.Should().BeTrue();
        reloadCalls.Should().Be(1);
        editor.IsDirty.Should().BeFalse();
        store.SavedEntries.Should().ContainSingle().Which.Paragraphs.Select(paragraph => paragraph.Text).Should().Equal(["Updated."]);
    }

    [Trait("Category", "Acceptance")]
    [Fact]
    public async Task Reload_keeps_the_dirty_draft_when_its_save_fails()
    {
        var first = EditorTestSupport.CreateEntry("2A", "Original.");
        var store = new FakeGamebookStore(first)
        {
            SaveResult = Result<Unit, EditorError>.Failure(new EditorDatabaseFailure("disk is locked")),
        };
        var editor = CreateEditor(store);
        var viewModel = new MainWindowViewModel(store, editor, EditorTestSupport.CreateCharacters(editor));
        var navigation = new EditorNavigationService(
            editor,
            new FakeDraftConfirmationService(UnsavedChangesDecision.Save));
        await viewModel.SelectEntryAsync(first.Id, TestContext.Current.CancellationToken);
        editor.Prose = "Updated.";
        var reloadCalls = 0;

        var reloaded = await navigation.ReloadAsync(
            _ =>
            {
                reloadCalls++;
                return Task.FromResult(true);
            },
            new EditorDraftContext(viewModel.SaveAsync, null),
            TestContext.Current.CancellationToken);

        reloaded.Should().BeFalse();
        reloadCalls.Should().Be(0);
        editor.Prose.Should().Be("Updated.");
        editor.IsDirty.Should().BeTrue();
    }

    [Trait("Category", "Acceptance")]
    [Fact]
    public async Task Reload_discard_resets_an_unselected_new_entry_draft()
    {
        var store = new FakeGamebookStore(EditorTestSupport.CreateEntry("2A", "Original."));
        var editor = CreateEditor(store);
        var viewModel = new MainWindowViewModel(store, editor, EditorTestSupport.CreateCharacters(editor));
        var navigation = new EditorNavigationService(
            editor,
            new FakeDraftConfirmationService(UnsavedChangesDecision.Discard));
        viewModel.NewEntry();
        editor.Prose = "Unsaved.";

        var reloaded = await navigation.ReloadAsync(
            async ct =>
            {
                await viewModel.RefreshAsync(ct);
                return true;
            },
            new EditorDraftContext(viewModel.SaveAsync, null),
            TestContext.Current.CancellationToken);

        reloaded.Should().BeTrue();
        viewModel.SelectedEntryId.Should().BeNull();
        editor.Prose.Should().Be(string.Empty);
        editor.IsDirty.Should().BeFalse();
        store.SavedEntries.Should().BeEmpty();
    }

    [Trait("Category", "Acceptance")]
    [Fact]
    public async Task Reload_cancels_without_replacing_the_dirty_draft()
    {
        var first = EditorTestSupport.CreateEntry("2A", "Original.");
        var store = new FakeGamebookStore(first);
        var editor = CreateEditor(store);
        var viewModel = new MainWindowViewModel(store, editor, EditorTestSupport.CreateCharacters(editor));
        var navigation = new EditorNavigationService(
            editor,
            new FakeDraftConfirmationService(UnsavedChangesDecision.Cancel));
        await viewModel.SelectEntryAsync(first.Id, TestContext.Current.CancellationToken);
        editor.Prose = "Unsaved.";
        var reloaded = false;

        var reload = await navigation.ReloadAsync(
            _ =>
            {
                reloaded = true;
                return Task.FromResult(true);
            },
            new EditorDraftContext(viewModel.SaveAsync, null),
            TestContext.Current.CancellationToken);

        reload.Should().BeFalse();
        reloaded.Should().BeFalse();
        editor.Prose.Should().Be("Unsaved.");
        editor.IsDirty.Should().BeTrue();
    }

    [Trait("Category", "Acceptance")]
    [Fact]
    public async Task Close_saves_the_dirty_draft_before_closing()
    {
        var first = EditorTestSupport.CreateEntry("2A", "Original.");
        var store = new FakeGamebookStore(first);
        var editor = CreateEditor(store);
        var viewModel = new MainWindowViewModel(store, editor, EditorTestSupport.CreateCharacters(editor));
        var navigation = new EditorNavigationService(
            editor,
            new FakeDraftConfirmationService(UnsavedChangesDecision.Save));
        await viewModel.SelectEntryAsync(first.Id, TestContext.Current.CancellationToken);
        editor.Prose = "Updated.";

        var canClose = await navigation.CanCloseAsync(
            new EditorDraftContext(viewModel.SaveAsync, null),
            TestContext.Current.CancellationToken);

        canClose.Should().BeTrue();
        editor.IsDirty.Should().BeFalse();
        store.SavedEntries.Should().ContainSingle().Which.Paragraphs.Select(paragraph => paragraph.Text).Should().Equal(["Updated."]);
    }

    [Trait("Category", "Acceptance")]
    [Fact]
    public async Task Close_keeps_the_dirty_draft_when_its_save_fails()
    {
        var first = EditorTestSupport.CreateEntry("2A", "Original.");
        var store = new FakeGamebookStore(first)
        {
            SaveResult = Result<Unit, EditorError>.Failure(new EditorDatabaseFailure("disk is locked")),
        };
        var editor = CreateEditor(store);
        var viewModel = new MainWindowViewModel(store, editor, EditorTestSupport.CreateCharacters(editor));
        var navigation = new EditorNavigationService(
            editor,
            new FakeDraftConfirmationService(UnsavedChangesDecision.Save));
        await viewModel.SelectEntryAsync(first.Id, TestContext.Current.CancellationToken);
        editor.Prose = "Updated.";

        var canClose = await navigation.CanCloseAsync(
            new EditorDraftContext(viewModel.SaveAsync, null),
            TestContext.Current.CancellationToken);

        canClose.Should().BeFalse();
        editor.Prose.Should().Be("Updated.");
        editor.IsDirty.Should().BeTrue();
    }

    [Trait("Category", "Acceptance")]
    [Fact]
    public async Task Close_discards_the_dirty_draft_after_confirmation()
    {
        var editor = CreateEditor(new FakeGamebookStore());
        var navigation = new EditorNavigationService(
            editor,
            new FakeDraftConfirmationService(UnsavedChangesDecision.Discard));
        editor.NewEntry();
        editor.Prose = "Unsaved.";

        var canClose = await navigation.CanCloseAsync(
            new EditorDraftContext(_ => Task.FromResult(true), null),
            TestContext.Current.CancellationToken);

        canClose.Should().BeTrue();
        editor.Prose.Should().Be("Unsaved.");
        editor.IsDirty.Should().BeTrue();
    }

    [Trait("Category", "Acceptance")]
    [Fact]
    public async Task Close_cancels_without_discarding_the_dirty_draft()
    {
        var editor = CreateEditor(new FakeGamebookStore());
        var navigation = new EditorNavigationService(
            editor,
            new FakeDraftConfirmationService(UnsavedChangesDecision.Cancel));
        editor.NewEntry();
        editor.Prose = "Unsaved.";

        var canClose = await navigation.CanCloseAsync(
            new EditorDraftContext(_ => Task.FromResult(true), null),
            TestContext.Current.CancellationToken);

        canClose.Should().BeFalse();
        editor.Prose.Should().Be("Unsaved.");
        editor.IsDirty.Should().BeTrue();
    }

    [Trait("Category", "Acceptance")]
    [Fact]
    public async Task NavigateToAsync_does_not_record_a_selection_superseded_by_a_newer_selection()
    {
        var first = EditorTestSupport.CreateEntry("2A", "First.");
        var second = EditorTestSupport.CreateEntry("2B", "Second.");
        var store = new FakeGamebookStore(first, second);
        store.DelayLoad(first.Id);
        var editor = CreateEditor(store);
        var viewModel = new MainWindowViewModel(store, editor, EditorTestSupport.CreateCharacters(editor));
        var navigation = new EditorNavigationService(editor, new FakeDraftConfirmationService());

        var context = new EditorNavigationContext(LoadWith(viewModel), viewModel.SaveAsync, null);

        var firstNavigation = navigation.NavigateToAsync(
            first.Id,
            context,
            TestContext.Current.CancellationToken);
        await store.WaitForDelayedLoadToStartAsync(TestContext.Current.CancellationToken);

        (await navigation.NavigateToAsync(
            second.Id,
            context,
            TestContext.Current.CancellationToken)).Should().BeTrue();

        store.ReleaseDelayedLoad();

        (await firstNavigation).Should().BeFalse();
        viewModel.SelectedEntryId.Should().Be(second.Id);
        navigation.CanGoBack.Should().BeFalse();
    }

    [Trait("Category", "Acceptance")]
    [Fact]
    public async Task Back_and_Forward_track_editor_entries_and_clear_forward_after_branching()
    {
        var first = EditorTestSupport.CreateEntry("2A", "First.");
        var second = EditorTestSupport.CreateEntry("2B", "Second.");
        var third = EditorTestSupport.CreateEntry("2C", "Third.");
        var branch = EditorTestSupport.CreateEntry("2D", "Branch.");
        var store = new FakeGamebookStore(first, second, third, branch);
        var editor = CreateEditor(store);
        var viewModel = new MainWindowViewModel(store, editor, EditorTestSupport.CreateCharacters(editor));
        var navigation = new EditorNavigationService(editor, new FakeDraftConfirmationService());

        var context = new EditorNavigationContext(LoadWith(viewModel), viewModel.SaveAsync, null);

        (await navigation.NavigateToAsync(first.Id, context, TestContext.Current.CancellationToken)).Should().BeTrue();
        (await navigation.NavigateToAsync(second.Id, context, TestContext.Current.CancellationToken)).Should().BeTrue();
        (await navigation.NavigateToAsync(third.Id, context, TestContext.Current.CancellationToken)).Should().BeTrue();
        navigation.CanGoBack.Should().BeTrue();
        navigation.CanGoForward.Should().BeFalse();

        (await navigation.GoBackAsync(context, TestContext.Current.CancellationToken)).Should().BeTrue();
        viewModel.SelectedEntryId.Should().Be(second.Id);
        navigation.CanGoForward.Should().BeTrue();

        (await navigation.GoForwardAsync(context, TestContext.Current.CancellationToken)).Should().BeTrue();
        viewModel.SelectedEntryId.Should().Be(third.Id);

        (await navigation.GoBackAsync(context, TestContext.Current.CancellationToken)).Should().BeTrue();
        (await navigation.NavigateToAsync(branch.Id, context, TestContext.Current.CancellationToken)).Should().BeTrue();

        viewModel.SelectedEntryId.Should().Be(branch.Id);
        navigation.CanGoForward.Should().BeFalse();
    }

    private static Func<EntryId, CancellationToken, Task<bool>> LoadWith(MainWindowViewModel viewModel) =>
        (id, ct) => viewModel.SelectEntryAsync(id, ct);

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
}
