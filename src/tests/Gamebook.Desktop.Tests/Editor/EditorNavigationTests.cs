using Gamebook.Application.Authoring;
using Gamebook.Domain;
using Gamebook.Editor.Services;
using Gamebook.Editor.ViewModels;

namespace Gamebook.Desktop.Tests.Editor;

public sealed class EditorNavigationTests
{
    [Fact]
    public void IsDirty_compares_the_current_draft_to_its_snapshot()
    {
        var editor = CreateEditor(new FakeGamebookStore());

        editor.NewEntry();
        editor.Prose = "Draft prose.";

        Assert.True(editor.IsDirty);

        editor.Prose = string.Empty;

        Assert.False(editor.IsDirty);
    }

    [Fact]
    public async Task Tree_selection_saves_a_dirty_draft_before_loading_the_target()
    {
        var first = CreateEntry("2A", "Original.");
        var second = CreateEntry("2B", "Second.");
        var store = new FakeGamebookStore(first, second);
        var editor = CreateEditor(store);
        var viewModel = new MainWindowViewModel(store, editor);
        var confirmation = new FakeDraftConfirmationService(UnsavedChangesDecision.Save);
        var navigation = new EditorNavigationService(editor, confirmation);
        await viewModel.SelectEntryAsync(first.Id, TestContext.Current.CancellationToken);
        editor.Prose = "Updated.";

        var navigated = await navigation.NavigateToAsync(
            second.Id,
            LoadWith(viewModel),
            viewModel.SaveAsync,
            owner: null,
            TestContext.Current.CancellationToken);

        Assert.True(navigated);
        Assert.Equal(second.Id, viewModel.SelectedEntryId);
        Assert.Equal("Second.", editor.Prose);
        Assert.Equal(["Updated."], Assert.Single(store.SavedEntries).Paragraphs.Select(paragraph => paragraph.Text));
        Assert.Equal(1, confirmation.Calls);
    }

    [Fact]
    public async Task Tree_selection_keeps_the_dirty_draft_when_its_save_fails()
    {
        var first = CreateEntry("2A", "Original.");
        var second = CreateEntry("2B", "Second.");
        var store = new FakeGamebookStore(first, second)
        {
            SaveResult = Result<Unit, EditorError>.Failure(new EditorDatabaseFailure("disk is locked"))
        };
        var editor = CreateEditor(store);
        var viewModel = new MainWindowViewModel(store, editor);
        var navigation = new EditorNavigationService(
            editor,
            new FakeDraftConfirmationService(UnsavedChangesDecision.Save));
        await viewModel.SelectEntryAsync(first.Id, TestContext.Current.CancellationToken);
        editor.Prose = "Updated.";

        var navigated = await navigation.NavigateToAsync(
            second.Id,
            LoadWith(viewModel),
            viewModel.SaveAsync,
            owner: null,
            TestContext.Current.CancellationToken);

        Assert.False(navigated);
        Assert.Equal(first.Id, viewModel.SelectedEntryId);
        Assert.Equal("Updated.", editor.Prose);
        Assert.True(editor.IsDirty);
    }

    [Fact]
    public async Task Tree_selection_discards_the_dirty_draft_before_loading_the_target()
    {
        var first = CreateEntry("2A", "Original.");
        var second = CreateEntry("2B", "Second.");
        var store = new FakeGamebookStore(first, second);
        var editor = CreateEditor(store);
        var viewModel = new MainWindowViewModel(store, editor);
        var navigation = new EditorNavigationService(
            editor,
            new FakeDraftConfirmationService(UnsavedChangesDecision.Discard));
        await viewModel.SelectEntryAsync(first.Id, TestContext.Current.CancellationToken);
        editor.Prose = "Unsaved.";

        var navigated = await navigation.NavigateToAsync(
            second.Id,
            LoadWith(viewModel),
            viewModel.SaveAsync,
            owner: null,
            TestContext.Current.CancellationToken);

        Assert.True(navigated);
        Assert.Equal(second.Id, viewModel.SelectedEntryId);
        Assert.Equal("Second.", editor.Prose);
        Assert.False(editor.IsDirty);
        Assert.Empty(store.SavedEntries);
    }

    [Fact]
    public async Task Tree_selection_rejects_late_edits_until_a_delayed_load_completes()
    {
        var first = CreateEntry("2A", "Original.");
        var second = CreateEntry("2B", "Second.");
        var store = new FakeGamebookStore(first, second);
        store.DelayLoad(second.Id);
        var editor = CreateEditor(store);
        var viewModel = new MainWindowViewModel(store, editor);
        var navigation = new EditorNavigationService(
            editor,
            new FakeDraftConfirmationService(UnsavedChangesDecision.Discard));
        await viewModel.SelectEntryAsync(first.Id, TestContext.Current.CancellationToken);
        editor.Prose = "Unsaved.";

        var navigationTask = navigation.NavigateToAsync(
            second.Id,
            LoadWith(viewModel),
            viewModel.SaveAsync,
            owner: null,
            TestContext.Current.CancellationToken);
        await store.WaitForDelayedLoadToStartAsync(TestContext.Current.CancellationToken);

        editor.Prose = "Late edit.";

        Assert.Equal("Unsaved.", editor.Prose);

        store.ReleaseDelayedLoad();

        Assert.True(await navigationTask);
        Assert.Equal(second.Id, viewModel.SelectedEntryId);
        Assert.Equal("Second.", editor.Prose);
        Assert.False(editor.IsDirty);
    }

    [Fact]
    public async Task Tree_selection_cancels_without_replacing_the_dirty_draft()
    {
        var first = CreateEntry("2A", "Original.");
        var second = CreateEntry("2B", "Second.");
        var store = new FakeGamebookStore(first, second);
        var editor = CreateEditor(store);
        var viewModel = new MainWindowViewModel(store, editor);
        var navigation = new EditorNavigationService(
            editor,
            new FakeDraftConfirmationService(UnsavedChangesDecision.Cancel));
        await viewModel.SelectEntryAsync(first.Id, TestContext.Current.CancellationToken);
        editor.Prose = "Unsaved.";

        var navigated = await navigation.NavigateToAsync(
            second.Id,
            LoadWith(viewModel),
            viewModel.SaveAsync,
            owner: null,
            TestContext.Current.CancellationToken);

        Assert.False(navigated);
        Assert.Equal(first.Id, viewModel.SelectedEntryId);
        Assert.Equal("Unsaved.", editor.Prose);
        Assert.True(editor.IsDirty);
        Assert.Empty(store.SavedEntries);
    }

    [Fact]
    public async Task New_entry_discards_the_dirty_draft_only_after_confirmation()
    {
        var first = CreateEntry("2A", "Original.");
        var store = new FakeGamebookStore(first);
        var editor = CreateEditor(store);
        var viewModel = new MainWindowViewModel(store, editor);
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
            viewModel.SaveAsync,
            owner: null,
            TestContext.Current.CancellationToken);

        Assert.True(created);
        Assert.Null(viewModel.SelectedEntryId);
        Assert.False(editor.IsDirty);
        Assert.Equal(string.Empty, editor.Prose);
    }

    [Fact]
    public async Task New_entry_saves_the_dirty_draft_before_creating_a_new_entry()
    {
        var first = CreateEntry("2A", "Original.");
        var store = new FakeGamebookStore(first);
        var editor = CreateEditor(store);
        var viewModel = new MainWindowViewModel(store, editor);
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
            viewModel.SaveAsync,
            owner: null,
            TestContext.Current.CancellationToken);

        Assert.True(created);
        Assert.Null(viewModel.SelectedEntryId);
        Assert.False(editor.IsDirty);
        Assert.Equal(["Updated."], Assert.Single(store.SavedEntries).Paragraphs.Select(paragraph => paragraph.Text));
    }

    [Fact]
    public async Task New_entry_keeps_the_dirty_draft_when_its_save_fails()
    {
        var first = CreateEntry("2A", "Original.");
        var store = new FakeGamebookStore(first)
        {
            SaveResult = Result<Unit, EditorError>.Failure(new EditorDatabaseFailure("disk is locked"))
        };
        var editor = CreateEditor(store);
        var viewModel = new MainWindowViewModel(store, editor);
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
            viewModel.SaveAsync,
            owner: null,
            TestContext.Current.CancellationToken);

        Assert.False(created);
        Assert.Equal(first.Id, viewModel.SelectedEntryId);
        Assert.Equal("Updated.", editor.Prose);
        Assert.True(editor.IsDirty);
    }

    [Fact]
    public async Task New_entry_cancels_without_replacing_the_dirty_draft()
    {
        var first = CreateEntry("2A", "Original.");
        var store = new FakeGamebookStore(first);
        var editor = CreateEditor(store);
        var viewModel = new MainWindowViewModel(store, editor);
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
            viewModel.SaveAsync,
            owner: null,
            TestContext.Current.CancellationToken);

        Assert.False(navigated);
        Assert.False(created);
        Assert.Equal(first.Id, viewModel.SelectedEntryId);
        Assert.Equal("Unsaved.", editor.Prose);
        Assert.True(editor.IsDirty);
        Assert.Empty(store.SavedEntries);
    }

    [Fact]
    public async Task Reload_saves_the_dirty_draft_before_reloading()
    {
        var first = CreateEntry("2A", "Original.");
        var store = new FakeGamebookStore(first);
        var editor = CreateEditor(store);
        var viewModel = new MainWindowViewModel(store, editor);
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
            viewModel.SaveAsync,
            owner: null,
            TestContext.Current.CancellationToken);

        Assert.True(reloaded);
        Assert.Equal(1, reloadCalls);
        Assert.False(editor.IsDirty);
        Assert.Equal(["Updated."], Assert.Single(store.SavedEntries).Paragraphs.Select(paragraph => paragraph.Text));
    }

    [Fact]
    public async Task Reload_keeps_the_dirty_draft_when_its_save_fails()
    {
        var first = CreateEntry("2A", "Original.");
        var store = new FakeGamebookStore(first)
        {
            SaveResult = Result<Unit, EditorError>.Failure(new EditorDatabaseFailure("disk is locked"))
        };
        var editor = CreateEditor(store);
        var viewModel = new MainWindowViewModel(store, editor);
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
            viewModel.SaveAsync,
            owner: null,
            TestContext.Current.CancellationToken);

        Assert.False(reloaded);
        Assert.Equal(0, reloadCalls);
        Assert.Equal("Updated.", editor.Prose);
        Assert.True(editor.IsDirty);
    }

    [Fact]
    public async Task Reload_discard_resets_an_unselected_new_entry_draft()
    {
        var store = new FakeGamebookStore(CreateEntry("2A", "Original."));
        var editor = CreateEditor(store);
        var viewModel = new MainWindowViewModel(store, editor);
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
            viewModel.SaveAsync,
            owner: null,
            TestContext.Current.CancellationToken);

        Assert.True(reloaded);
        Assert.Null(viewModel.SelectedEntryId);
        Assert.Equal(string.Empty, editor.Prose);
        Assert.False(editor.IsDirty);
        Assert.Empty(store.SavedEntries);
    }

    [Fact]
    public async Task Reload_cancels_without_replacing_the_dirty_draft()
    {
        var first = CreateEntry("2A", "Original.");
        var store = new FakeGamebookStore(first);
        var editor = CreateEditor(store);
        var viewModel = new MainWindowViewModel(store, editor);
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
            viewModel.SaveAsync,
            owner: null,
            TestContext.Current.CancellationToken);

        Assert.False(reload);
        Assert.False(reloaded);
        Assert.Equal("Unsaved.", editor.Prose);
        Assert.True(editor.IsDirty);
    }

    [Fact]
    public async Task Close_saves_the_dirty_draft_before_closing()
    {
        var first = CreateEntry("2A", "Original.");
        var store = new FakeGamebookStore(first);
        var editor = CreateEditor(store);
        var viewModel = new MainWindowViewModel(store, editor);
        var navigation = new EditorNavigationService(
            editor,
            new FakeDraftConfirmationService(UnsavedChangesDecision.Save));
        await viewModel.SelectEntryAsync(first.Id, TestContext.Current.CancellationToken);
        editor.Prose = "Updated.";

        var canClose = await navigation.CanCloseAsync(
            viewModel.SaveAsync,
            owner: null,
            TestContext.Current.CancellationToken);

        Assert.True(canClose);
        Assert.False(editor.IsDirty);
        Assert.Equal(["Updated."], Assert.Single(store.SavedEntries).Paragraphs.Select(paragraph => paragraph.Text));
    }

    [Fact]
    public async Task Close_keeps_the_dirty_draft_when_its_save_fails()
    {
        var first = CreateEntry("2A", "Original.");
        var store = new FakeGamebookStore(first)
        {
            SaveResult = Result<Unit, EditorError>.Failure(new EditorDatabaseFailure("disk is locked"))
        };
        var editor = CreateEditor(store);
        var viewModel = new MainWindowViewModel(store, editor);
        var navigation = new EditorNavigationService(
            editor,
            new FakeDraftConfirmationService(UnsavedChangesDecision.Save));
        await viewModel.SelectEntryAsync(first.Id, TestContext.Current.CancellationToken);
        editor.Prose = "Updated.";

        var canClose = await navigation.CanCloseAsync(
            viewModel.SaveAsync,
            owner: null,
            TestContext.Current.CancellationToken);

        Assert.False(canClose);
        Assert.Equal("Updated.", editor.Prose);
        Assert.True(editor.IsDirty);
    }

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
            _ => Task.FromResult(true),
            owner: null,
            TestContext.Current.CancellationToken);

        Assert.True(canClose);
        Assert.Equal("Unsaved.", editor.Prose);
        Assert.True(editor.IsDirty);
    }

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
            _ => Task.FromResult(true),
            owner: null,
            TestContext.Current.CancellationToken);

        Assert.False(canClose);
        Assert.Equal("Unsaved.", editor.Prose);
        Assert.True(editor.IsDirty);
    }

    [Fact]
    public async Task NavigateToAsync_does_not_record_a_selection_superseded_by_a_newer_selection()
    {
        var first = CreateEntry("2A", "First.");
        var second = CreateEntry("2B", "Second.");
        var store = new FakeGamebookStore(first, second);
        store.DelayLoad(first.Id);
        var editor = CreateEditor(store);
        var viewModel = new MainWindowViewModel(store, editor);
        var navigation = new EditorNavigationService(editor, new FakeDraftConfirmationService());

        var firstNavigation = navigation.NavigateToAsync(
            first.Id,
            LoadWith(viewModel),
            viewModel.SaveAsync,
            null,
            TestContext.Current.CancellationToken);
        await store.WaitForDelayedLoadToStartAsync(TestContext.Current.CancellationToken);

        Assert.True(await navigation.NavigateToAsync(
            second.Id,
            LoadWith(viewModel),
            viewModel.SaveAsync,
            null,
            TestContext.Current.CancellationToken));

        store.ReleaseDelayedLoad();

        Assert.False(await firstNavigation);
        Assert.Equal(second.Id, viewModel.SelectedEntryId);
        Assert.False(navigation.CanGoBack);
    }

    [Fact]
    public async Task Back_and_Forward_track_editor_entries_and_clear_forward_after_branching()
    {
        var first = CreateEntry("2A", "First.");
        var second = CreateEntry("2B", "Second.");
        var third = CreateEntry("2C", "Third.");
        var branch = CreateEntry("2D", "Branch.");
        var store = new FakeGamebookStore(first, second, third, branch);
        var editor = CreateEditor(store);
        var viewModel = new MainWindowViewModel(store, editor);
        var navigation = new EditorNavigationService(editor, new FakeDraftConfirmationService());

        Assert.True(await navigation.NavigateToAsync(first.Id, LoadWith(viewModel), viewModel.SaveAsync, null, TestContext.Current.CancellationToken));
        Assert.True(await navigation.NavigateToAsync(second.Id, LoadWith(viewModel), viewModel.SaveAsync, null, TestContext.Current.CancellationToken));
        Assert.True(await navigation.NavigateToAsync(third.Id, LoadWith(viewModel), viewModel.SaveAsync, null, TestContext.Current.CancellationToken));
        Assert.True(navigation.CanGoBack);
        Assert.False(navigation.CanGoForward);

        Assert.True(await navigation.GoBackAsync(LoadWith(viewModel), viewModel.SaveAsync, null, TestContext.Current.CancellationToken));
        Assert.Equal(second.Id, viewModel.SelectedEntryId);
        Assert.True(navigation.CanGoForward);

        Assert.True(await navigation.GoForwardAsync(LoadWith(viewModel), viewModel.SaveAsync, null, TestContext.Current.CancellationToken));
        Assert.Equal(third.Id, viewModel.SelectedEntryId);

        Assert.True(await navigation.GoBackAsync(LoadWith(viewModel), viewModel.SaveAsync, null, TestContext.Current.CancellationToken));
        Assert.True(await navigation.NavigateToAsync(branch.Id, LoadWith(viewModel), viewModel.SaveAsync, null, TestContext.Current.CancellationToken));

        Assert.Equal(branch.Id, viewModel.SelectedEntryId);
        Assert.False(navigation.CanGoForward);
    }

    private static Func<EntryId, CancellationToken, Task<bool>> LoadWith(MainWindowViewModel viewModel) =>
        (id, ct) => viewModel.SelectEntryAsync(id, ct);

    private static EntryEditorViewModel CreateEditor(FakeGamebookStore store) =>
        new(new EditorAuthoringService(store, new FakeStartEntryStore()), store);

    private static Entry CreateEntry(string code, string prose) =>
        new(
            new EntryId(new ActId("Act A"), new ChapterId("Chapter 1"), new SceneId("Scene East"), new EntryCode(code)),
            [new Paragraph(prose)],
            []);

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
