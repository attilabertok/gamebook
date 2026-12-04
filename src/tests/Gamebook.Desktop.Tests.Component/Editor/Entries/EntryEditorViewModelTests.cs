using System.Collections.Immutable;
using FluentAssertions;
using Gamebook.Application.Authoring;
using Gamebook.Application.Authoring.Errors;
using Gamebook.Desktop.Testing.Common.Editor;
using Gamebook.Desktop.Testing.Common.Editor.StartingEntry;
using Gamebook.Domain.Entries;
using Gamebook.Domain.Foundation;
using Gamebook.Editor.Entries;
using Gamebook.Editor.Workspace;
using Xunit.Sdk;

namespace Gamebook.Desktop.Tests.Component.Editor.Entries;

public sealed class EntryEditorViewModelTests
{
    [Fact]
    public async Task RefreshAsync_groups_entries_by_act_chapter_scene_and_marks_empty_entries_as_placeholders()
    {
        var populated = CreateEntry(EditorTestSupport.CreateEntryId("Act A", "Chapter 1", "Scene East", "2A"), "First paragraph.");
        var placeholder = CreateEntry(EditorTestSupport.CreateEntryId("Act A", "Chapter 1", "Scene East", "2B"), Array.Empty<string?>());
        var otherScene = CreateEntry(EditorTestSupport.CreateEntryId("Act A", "Chapter 1", "Scene West", "1"), "Other scene.");
        var store = new FakeGamebookStore(populated, placeholder, otherScene);
        var editor = CreateEditor(store);
        var viewModel = new MainWindowViewModel(store, editor, EditorTestSupport.CreateCharacters(editor));

        await viewModel.RefreshAsync(TestContext.Current.CancellationToken);

        var act = viewModel.Acts.Should().ContainSingle().Which;
        act.Label.Should().Be("Act A");
        var chapter = act.Children.Should().ContainSingle().Which;
        chapter.Label.Should().Be("Chapter 1");
        chapter.Children.Select(node => node.Label).ToArray().Should().Equal(["Scene East", "Scene West"]);
        var eastEntries = chapter.Children[0].Children;
        eastEntries.Select(node => node.Label).ToArray().Should().Equal(["2A", "2B"]);
        eastEntries[0].IsPlaceholder.Should().BeFalse();
        eastEntries[1].IsPlaceholder.Should().BeTrue();
    }

    [Fact]
    public async Task SelectEntryAsync_formats_paragraphs_and_locks_an_existing_identity()
    {
        var entry = CreateEntry(
            EditorTestSupport.CreateEntryId("Act A", "Chapter 1", "Scene East", "2A"),
            "First paragraph.",
            "Second paragraph.");
        var store = new FakeGamebookStore(entry);
        var editor = CreateEditor(store);
        var viewModel = new MainWindowViewModel(store, editor, EditorTestSupport.CreateCharacters(editor));

        await viewModel.SelectEntryAsync(entry.Id, TestContext.Current.CancellationToken);

        viewModel.SelectedEntryId.Should().Be(entry.Id);
        editor.IsExistingEntry.Should().BeTrue();
        editor.IsIdentityReadOnly.Should().BeTrue();
        editor.Act.Should().Be("Act A");
        editor.Chapter.Should().Be("Chapter 1");
        editor.Scene.Should().Be("Scene East");
        editor.Code.Should().Be("2A");
        editor.Prose.Should().Be("First paragraph.\n\nSecond paragraph.");
    }

    [Fact]
    public void NewEntry_creates_an_unsaved_draft_with_an_editable_identity()
    {
        var store = new FakeGamebookStore(CreateEntry(EditorTestSupport.CreateEntryId("Act A", "Chapter 1", "Scene East", "2A"), "Saved."));
        var editor = CreateEditor(store);
        var viewModel = new MainWindowViewModel(store, editor, EditorTestSupport.CreateCharacters(editor));

        viewModel.NewEntry();

        viewModel.SelectedEntryId.Should().BeNull();
        editor.IsExistingEntry.Should().BeFalse();
        editor.IsIdentityReadOnly.Should().BeFalse();
        editor.Act.Should().Be(string.Empty);
        editor.Chapter.Should().Be(string.Empty);
        editor.Scene.Should().Be(string.Empty);
        editor.Code.Should().Be(string.Empty);
        editor.Prose.Should().Be(string.Empty);
    }

    [Fact]
    public void Editing_a_draft_marks_it_as_having_unsaved_changes()
    {
        var store = new FakeGamebookStore();
        var editor = CreateEditor(store);
        var viewModel = new MainWindowViewModel(store, editor, EditorTestSupport.CreateCharacters(editor));

        viewModel.NewEntry();

        editor.HasUnsavedChanges.Should().BeFalse();

        editor.Prose = "Draft prose.";

        editor.HasUnsavedChanges.Should().BeTrue();
    }

    [Fact]
    public async Task SaveAsync_persists_a_valid_draft_and_refreshes_the_tree()
    {
        var store = new FakeGamebookStore();
        var editor = CreateEditor(store);
        var viewModel = new MainWindowViewModel(store, editor, EditorTestSupport.CreateCharacters(editor));
        viewModel.NewEntry();
        editor.Act = "Act A";
        editor.Chapter = "Chapter 1";
        editor.Scene = "Scene East";
        editor.Code = "2A";
        editor.Prose = "First paragraph.\n\nSecond paragraph.";

        var saved = await viewModel.SaveAsync(TestContext.Current.CancellationToken);

        saved.Should().BeTrue();
        var entry = store.SavedEntries.Should().ContainSingle().Which;
        entry.Id.Should().Be(EditorTestSupport.CreateEntryId("Act A", "Chapter 1", "Scene East", "2A"));
        entry.Paragraphs.Select(paragraph => paragraph.Text).ToArray().Should().Equal(["First paragraph.", "Second paragraph."]);
        editor.IsExistingEntry.Should().BeTrue();
        editor.IsIdentityReadOnly.Should().BeTrue();
        viewModel.SelectedEntryId.Should().Be(entry.Id);
        var scene = viewModel.Acts.Should().ContainSingle().Which.Children.Should().ContainSingle().Which.Children.Should().ContainSingle().Which;
        scene.Children.Should().ContainSingle().Which.Label.Should().Be("2A");
    }

    [Fact]
    public async Task SaveAsync_preserves_loaded_choices_when_only_prose_changes()
    {
        var firstTarget = EditorTestSupport.CreateEntryId("Act A", "Chapter 1", "Scene East", "2B");
        var secondTarget = EditorTestSupport.CreateEntryId("Act B", "Chapter 3", "Scene North", "9");
        var entry = new Entry(
            EditorTestSupport.CreateEntryId("Act A", "Chapter 1", "Scene East", "2A"),
            [new Paragraph("Original prose.")],
            [
                new Choice("Open the door", firstTarget),
                new Choice("Take the stairs", secondTarget)
            ]);
        var store = new FakeGamebookStore(entry);
        var editor = CreateEditor(store);
        var viewModel = new MainWindowViewModel(store, editor, EditorTestSupport.CreateCharacters(editor));

        await viewModel.SelectEntryAsync(entry.Id, TestContext.Current.CancellationToken);
        editor.Prose = "Revised prose.";

        var saved = await viewModel.SaveAsync(TestContext.Current.CancellationToken);

        saved.Should().BeTrue();
        var persisted = store.SavedEntries.Should().ContainSingle().Which;
        persisted.Choices.Select(choice => choice.Text).ToArray().Should().Equal(["Open the door", "Take the stairs"]);
        persisted.Choices.Select(choice => choice.Target).ToArray().Should().Equal([firstTarget, secondTarget]);
        var reloaded = await store.LoadEntry(entry.Id, TestContext.Current.CancellationToken);
        reloaded.Match(
                onSuccess: static value => value.Choices.Select(choice => choice.Target).ToArray(),
                onFailure: error => throw new XunitException(error.ToString())).Should().Equal([firstTarget, secondTarget]);
    }

    [Fact]
    public async Task SaveAsync_surfaces_a_persistence_failure_without_treating_the_draft_as_saved()
    {
        var store = new FakeGamebookStore
        {
            SaveResult = Result<Unit, EditorErrorBase>.Failure(new EditorDatabaseFailure("disk is locked")),
        };
        var editor = CreateEditor(store);
        var viewModel = new MainWindowViewModel(store, editor, EditorTestSupport.CreateCharacters(editor));
        viewModel.NewEntry();
        editor.Act = "Act A";
        editor.Chapter = "Chapter 1";
        editor.Scene = "Scene East";
        editor.Code = "2A";
        editor.Prose = "Draft prose.";

        var saved = await viewModel.SaveAsync(TestContext.Current.CancellationToken);

        saved.Should().BeFalse();
        editor.IsExistingEntry.Should().BeFalse();
        editor.ErrorMessage.Should().Contain("disk is locked");
        viewModel.Acts.Should().BeEmpty();
    }

    [Fact]
    public async Task RefreshAsync_retains_the_selected_entry_when_it_is_still_present()
    {
        var selected = CreateEntry(EditorTestSupport.CreateEntryId("Act A", "Chapter 1", "Scene East", "2A"), "Before refresh.");
        var other = CreateEntry(EditorTestSupport.CreateEntryId("Act A", "Chapter 1", "Scene East", "2B"), "Other.");
        var store = new FakeGamebookStore(selected, other);
        var editor = CreateEditor(store);
        var viewModel = new MainWindowViewModel(store, editor, EditorTestSupport.CreateCharacters(editor));
        await viewModel.SelectEntryAsync(selected.Id, TestContext.Current.CancellationToken);
        store.Replace(CreateEntry(EditorTestSupport.CreateEntryId("Act A", "Chapter 1", "Scene East", "2A"), "After refresh."), other);

        await viewModel.RefreshAsync(TestContext.Current.CancellationToken);

        viewModel.SelectedEntryId.Should().Be(selected.Id);
        editor.Prose.Should().Be("After refresh.");
    }

    [Fact]
    public async Task RefreshAsync_resets_an_unselected_new_entry_draft()
    {
        var store = new FakeGamebookStore(
            CreateEntry(EditorTestSupport.CreateEntryId("Act A", "Chapter 1", "Scene East", "2A"), "Existing entry."));
        var editor = CreateEditor(store);
        var viewModel = new MainWindowViewModel(store, editor, EditorTestSupport.CreateCharacters(editor));
        viewModel.NewEntry();
        editor.Act = "Act B";
        editor.Chapter = "Chapter 2";
        editor.Scene = "Scene West";
        editor.Code = "9";
        editor.Prose = "Unsaved draft.";

        await viewModel.RefreshAsync(TestContext.Current.CancellationToken);

        viewModel.SelectedEntryId.Should().BeNull();
        editor.IsExistingEntry.Should().BeFalse();
        editor.Act.Should().Be(string.Empty);
        editor.Chapter.Should().Be(string.Empty);
        editor.Scene.Should().Be(string.Empty);
        editor.Code.Should().Be(string.Empty);
        editor.Prose.Should().Be(string.Empty);
        editor.IsDirty.Should().BeFalse();
    }

    [Fact]
    public async Task SelectEntryAsync_keeps_the_newer_selection_when_an_earlier_load_finishes_later()
    {
        var first = CreateEntry(EditorTestSupport.CreateEntryId("Act A", "Chapter 1", "Scene East", "2A"), "First entry.");
        var second = CreateEntry(EditorTestSupport.CreateEntryId("Act A", "Chapter 1", "Scene East", "2B"), "Second entry.");
        var store = new FakeGamebookStore(first, second);
        store.DelayLoad(first.Id);
        var editor = CreateEditor(store);
        var viewModel = new MainWindowViewModel(store, editor, EditorTestSupport.CreateCharacters(editor));

        var firstSelection = viewModel.SelectEntryAsync(first.Id, TestContext.Current.CancellationToken);
        await store.WaitForDelayedLoadToStartAsync(TestContext.Current.CancellationToken);

        await viewModel.SelectEntryAsync(second.Id, TestContext.Current.CancellationToken);
        store.ReleaseDelayedLoad();
        await firstSelection;

        viewModel.SelectedEntryId.Should().Be(second.Id);
        editor.Prose.Should().Be("Second entry.");
    }

    [Fact]
    public async Task RefreshAsync_does_not_override_an_in_flight_selection()
    {
        var first = CreateEntry(EditorTestSupport.CreateEntryId("Act A", "Chapter 1", "Scene East", "2A"), "First entry.");
        var second = CreateEntry(EditorTestSupport.CreateEntryId("Act A", "Chapter 1", "Scene East", "2B"), "Second entry.");
        var store = new FakeGamebookStore(first, second);
        var editor = CreateEditor(store);
        var viewModel = new MainWindowViewModel(store, editor, EditorTestSupport.CreateCharacters(editor));
        await viewModel.SelectEntryAsync(first.Id, TestContext.Current.CancellationToken);
        store.DelayLoad(second.Id);

        var secondSelection = viewModel.SelectEntryAsync(second.Id, TestContext.Current.CancellationToken);
        await store.WaitForDelayedLoadToStartAsync(TestContext.Current.CancellationToken);

        await viewModel.RefreshAsync(TestContext.Current.CancellationToken);
        store.ReleaseDelayedLoad();
        await secondSelection;

        viewModel.SelectedEntryId.Should().Be(second.Id);
        editor.Prose.Should().Be("Second entry.");
    }

    [Fact]
    public async Task RefreshAsync_does_not_allow_an_older_load_to_overwrite_a_newly_saved_entry()
    {
        var existing = CreateEntry(EditorTestSupport.CreateEntryId("Act A", "Chapter 1", "Scene East", "2A"), "Existing entry.");
        var store = new FakeGamebookStore(existing);
        var editor = CreateEditor(store);
        var viewModel = new MainWindowViewModel(store, editor, EditorTestSupport.CreateCharacters(editor));
        await viewModel.RefreshAsync(TestContext.Current.CancellationToken);
        store.DelayNextEntriesLoad();

        var olderRefresh = viewModel.RefreshAsync(TestContext.Current.CancellationToken);
        await store.WaitForDelayedEntriesLoadToStartAsync(TestContext.Current.CancellationToken);

        viewModel.NewEntry();
        editor.Act = "Act A";
        editor.Chapter = "Chapter 1";
        editor.Scene = "Scene East";
        editor.Code = "2B";
        editor.Prose = "Newly saved entry.";

        (await viewModel.SaveAsync(TestContext.Current.CancellationToken)).Should().BeTrue();
        var savedId = EditorTestSupport.CreateEntryId("Act A", "Chapter 1", "Scene East", "2B");
        viewModel.SelectedEntryId.Should().Be(savedId);
        GetEntryCodes(viewModel).ToArray().Should().Equal(["2A", "2B"]);

        store.ReleaseDelayedEntriesLoad();
        await olderRefresh;

        viewModel.SelectedEntryId.Should().Be(savedId);
        GetEntryCodes(viewModel).ToArray().Should().Equal(["2A", "2B"]);
    }

    [Fact]
    public async Task SaveAsync_does_not_override_a_selection_made_while_the_save_is_in_flight()
    {
        var first = CreateEntry(EditorTestSupport.CreateEntryId("Act A", "Chapter 1", "Scene East", "2A"), "First entry.");
        var second = CreateEntry(EditorTestSupport.CreateEntryId("Act A", "Chapter 1", "Scene East", "2B"), "Second entry.");
        var store = new FakeGamebookStore(first, second);
        var editor = CreateEditor(store);
        var viewModel = new MainWindowViewModel(store, editor, EditorTestSupport.CreateCharacters(editor));
        await viewModel.SelectEntryAsync(first.Id, TestContext.Current.CancellationToken);
        editor.Prose = "Updated first entry.";
        store.DelaySave();

        var save = viewModel.SaveAsync(TestContext.Current.CancellationToken);
        await store.WaitForDelayedSaveToStartAsync(TestContext.Current.CancellationToken);
        await viewModel.SelectEntryAsync(second.Id, TestContext.Current.CancellationToken);

        store.ReleaseDelayedSave();
        (await save).Should().BeTrue();

        viewModel.SelectedEntryId.Should().Be(second.Id);
        editor.Prose.Should().Be("Second entry.");
    }

    private static EntryEditorViewModel CreateEditor(FakeGamebookStore store) =>
        new(new EditorAuthoringService(store, new FakeStartEntryStore()), store);

    private static Entry CreateEntry(
        EntryId id,
        params string?[] text) =>
        new(
            id,
            [
                .. text
                    .Where(paragraph => paragraph is not null)
                    .Select(paragraph => new Paragraph(paragraph!))
            ],
            ImmutableArray<Choice>.Empty);

    private static IEnumerable<string> GetEntryCodes(MainWindowViewModel viewModel) =>
        viewModel.Acts.SelectMany(
            act => act.Children.SelectMany(
                chapter => chapter.Children.SelectMany(
                    scene => scene.Children.Select(entry => entry.Label))));
}
