using System.Collections.Immutable;
using Gamebook.Application;
using Gamebook.Application.Authoring;
using Gamebook.Domain;
using Gamebook.Editor.ViewModels;
using Xunit.Sdk;

namespace Gamebook.Desktop.Tests.Editor;

public sealed class EntryEditorViewModelTests
{
    [Fact]
    public async Task RefreshAsync_groups_entries_by_act_chapter_scene_and_marks_empty_entries_as_placeholders()
    {
        var populated = CreateEntry("Act A", "Chapter 1", "Scene East", "2A", "First paragraph.");
        var placeholder = CreateEntry("Act A", "Chapter 1", "Scene East", "2B", Array.Empty<string?>());
        var otherScene = CreateEntry("Act A", "Chapter 1", "Scene West", "1", "Other scene.");
        var store = new FakeGamebookStore(populated, placeholder, otherScene);
        var editor = CreateEditor(store);
        var viewModel = new MainWindowViewModel(store, editor);

        await viewModel.RefreshAsync(TestContext.Current.CancellationToken);

        var act = Assert.Single(viewModel.Acts);
        Assert.Equal("Act A", act.Label);
        var chapter = Assert.Single(act.Children);
        Assert.Equal("Chapter 1", chapter.Label);
        Assert.Equal(["Scene East", "Scene West"], chapter.Children.Select(node => node.Label).ToArray());
        var eastEntries = chapter.Children[0].Children;
        Assert.Equal(["2A", "2B"], eastEntries.Select(node => node.Label).ToArray());
        Assert.False(eastEntries[0].IsPlaceholder);
        Assert.True(eastEntries[1].IsPlaceholder);
    }

    [Fact]
    public async Task SelectEntryAsync_formats_paragraphs_and_locks_an_existing_identity()
    {
        var entry = CreateEntry(
            "Act A",
            "Chapter 1",
            "Scene East",
            "2A",
            "First paragraph.",
            "Second paragraph.");
        var store = new FakeGamebookStore(entry);
        var editor = CreateEditor(store);
        var viewModel = new MainWindowViewModel(store, editor);

        await viewModel.SelectEntryAsync(entry.Id, TestContext.Current.CancellationToken);

        Assert.Equal(entry.Id, viewModel.SelectedEntryId);
        Assert.True(editor.IsExistingEntry);
        Assert.True(editor.IsIdentityReadOnly);
        Assert.Equal("Act A", editor.Act);
        Assert.Equal("Chapter 1", editor.Chapter);
        Assert.Equal("Scene East", editor.Scene);
        Assert.Equal("2A", editor.Code);
        Assert.Equal("First paragraph.\n\nSecond paragraph.", editor.Prose);
    }

    [Fact]
    public void NewEntry_creates_an_unsaved_draft_with_an_editable_identity()
    {
        var store = new FakeGamebookStore(CreateEntry("Act A", "Chapter 1", "Scene East", "2A", "Saved."));
        var editor = CreateEditor(store);
        var viewModel = new MainWindowViewModel(store, editor);

        viewModel.NewEntry();

        Assert.Null(viewModel.SelectedEntryId);
        Assert.False(editor.IsExistingEntry);
        Assert.False(editor.IsIdentityReadOnly);
        Assert.Equal(string.Empty, editor.Act);
        Assert.Equal(string.Empty, editor.Chapter);
        Assert.Equal(string.Empty, editor.Scene);
        Assert.Equal(string.Empty, editor.Code);
        Assert.Equal(string.Empty, editor.Prose);
    }

    [Fact]
    public async Task SaveAsync_persists_a_valid_draft_and_refreshes_the_tree()
    {
        var store = new FakeGamebookStore();
        var editor = CreateEditor(store);
        var viewModel = new MainWindowViewModel(store, editor);
        viewModel.NewEntry();
        editor.Act = "Act A";
        editor.Chapter = "Chapter 1";
        editor.Scene = "Scene East";
        editor.Code = "2A";
        editor.Prose = "First paragraph.\n\nSecond paragraph.";

        var saved = await viewModel.SaveAsync(TestContext.Current.CancellationToken);

        Assert.True(saved);
        var entry = Assert.Single(store.SavedEntries);
        Assert.Equal(CreateEntryId("Act A", "Chapter 1", "Scene East", "2A"), entry.Id);
        Assert.Equal(["First paragraph.", "Second paragraph."], entry.Paragraphs.Select(paragraph => paragraph.Text).ToArray());
        Assert.True(editor.IsExistingEntry);
        Assert.True(editor.IsIdentityReadOnly);
        Assert.Equal(entry.Id, viewModel.SelectedEntryId);
        var scene = Assert.Single(Assert.Single(Assert.Single(viewModel.Acts).Children).Children);
        Assert.Equal("2A", Assert.Single(scene.Children).Label);
    }

    [Fact]
    public async Task SaveAsync_surfaces_a_persistence_failure_without_treating_the_draft_as_saved()
    {
        var store = new FakeGamebookStore
        {
            SaveResult = Result<Unit, EditorError>.Failure(new EditorDatabaseFailure("disk is locked"))
        };
        var editor = CreateEditor(store);
        var viewModel = new MainWindowViewModel(store, editor);
        viewModel.NewEntry();
        editor.Act = "Act A";
        editor.Chapter = "Chapter 1";
        editor.Scene = "Scene East";
        editor.Code = "2A";
        editor.Prose = "Draft prose.";

        var saved = await viewModel.SaveAsync(TestContext.Current.CancellationToken);

        Assert.False(saved);
        Assert.False(editor.IsExistingEntry);
        Assert.Contains("disk is locked", editor.ErrorMessage);
        Assert.Empty(viewModel.Acts);
    }

    [Fact]
    public async Task RefreshAsync_retains_the_selected_entry_when_it_is_still_present()
    {
        var selected = CreateEntry("Act A", "Chapter 1", "Scene East", "2A", "Before refresh.");
        var other = CreateEntry("Act A", "Chapter 1", "Scene East", "2B", "Other.");
        var store = new FakeGamebookStore(selected, other);
        var editor = CreateEditor(store);
        var viewModel = new MainWindowViewModel(store, editor);
        await viewModel.SelectEntryAsync(selected.Id, TestContext.Current.CancellationToken);
        store.Replace(CreateEntry("Act A", "Chapter 1", "Scene East", "2A", "After refresh."), other);

        await viewModel.RefreshAsync(TestContext.Current.CancellationToken);

        Assert.Equal(selected.Id, viewModel.SelectedEntryId);
        Assert.Equal("After refresh.", editor.Prose);
    }

    private static EntryEditorViewModel CreateEditor(FakeGamebookStore store) =>
        new(new EditorAuthoringService(store, new FakeStartEntryStore()), store);

    private static Entry CreateEntry(
        string act,
        string chapter,
        string scene,
        string code,
        params string?[] text) =>
        new(
            CreateEntryId(act, chapter, scene, code),
            text
                .Where(paragraph => paragraph is not null)
                .Select(paragraph => new Paragraph(paragraph!))
                .ToImmutableArray(),
            ImmutableArray<Choice>.Empty);

    private static EntryId CreateEntryId(string act, string chapter, string scene, string code) =>
        new(new ActId(act), new ChapterId(chapter), new SceneId(scene), new EntryCode(code));
}

internal sealed class FakeGamebookStore(params Entry[] entries) : IGamebookStore
{
    private readonly Dictionary<EntryId, Entry> _entries = entries.ToDictionary(entry => entry.Id);

    public List<Entry> SavedEntries { get; } = [];

    public Result<Unit, EditorError>? SaveResult { get; init; }

    public void Replace(params Entry[] entries)
    {
        _entries.Clear();

        foreach (var entry in entries)
        {
            _entries.Add(entry.Id, entry);
        }
    }

    public Task<Result<Entry, EditorError>> LoadEntry(EntryId id, CancellationToken ct) =>
        Task.FromResult(
            _entries.TryGetValue(id, out var entry)
                ? Result<Entry, EditorError>.Success(entry)
                : Result<Entry, EditorError>.Failure(new EntryDoesNotExist(id)));

    public Task<Result<ImmutableArray<EntryId>, EditorError>> GetEntryIds(CancellationToken ct) =>
        Task.FromResult(Result<ImmutableArray<EntryId>, EditorError>.Success(_entries.Keys.ToImmutableArray()));

    public Task<Result<Unit, EditorError>> CreateEntryIfAbsent(Entry entry, CancellationToken ct) =>
        Task.FromResult(Result<Unit, EditorError>.Success(Unit.Value));

    public Task<Result<Unit, EditorError>> SaveEntry(Entry entry, CancellationToken ct)
    {
        SavedEntries.Add(entry);

        if (SaveResult is { } result)
        {
            return Task.FromResult(result);
        }

        _entries[entry.Id] = entry;
        return Task.FromResult(Result<Unit, EditorError>.Success(Unit.Value));
    }

    public Task<Result<Unit, EditorError>> DeleteEntry(EntryId id, CancellationToken ct) =>
        Task.FromResult(Result<Unit, EditorError>.Success(Unit.Value));

    public Task<Result<ImmutableArray<Entry>, EditorError>> LoadEntries(CancellationToken ct) =>
        Task.FromResult(Result<ImmutableArray<Entry>, EditorError>.Success(_entries.Values.ToImmutableArray()));
}

internal sealed class FakeStartEntryStore : IGamebookStartEntryStore
{
    public Task<Result<Option<EntryId>, ReaderError>> LoadStartEntry(CancellationToken ct) =>
        Task.FromResult(Result<Option<EntryId>, ReaderError>.Success(Option<EntryId>.None()));

    public Task<Result<Option<EntryId>, ReaderError>> SaveStartEntry(Option<EntryId> startEntryId, CancellationToken ct) =>
        Task.FromResult(Result<Option<EntryId>, ReaderError>.Success(startEntryId));
}
