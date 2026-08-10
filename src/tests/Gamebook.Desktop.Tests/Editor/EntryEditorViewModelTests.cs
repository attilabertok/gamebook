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
    public void Editing_a_draft_marks_it_as_having_unsaved_changes()
    {
        var store = new FakeGamebookStore();
        var editor = CreateEditor(store);
        var viewModel = new MainWindowViewModel(store, editor);

        viewModel.NewEntry();

        Assert.False(editor.HasUnsavedChanges);

        editor.Prose = "Draft prose.";

        Assert.True(editor.HasUnsavedChanges);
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
    public async Task SaveAsync_preserves_loaded_choices_when_only_prose_changes()
    {
        var firstTarget = CreateEntryId("Act A", "Chapter 1", "Scene East", "2B");
        var secondTarget = CreateEntryId("Act B", "Chapter 3", "Scene North", "9");
        var entry = new Entry(
            CreateEntryId("Act A", "Chapter 1", "Scene East", "2A"),
            ImmutableArray.Create(new Paragraph("Original prose.")),
            ImmutableArray.Create(
                new Choice("Open the door", firstTarget),
                new Choice("Take the stairs", secondTarget)));
        var store = new FakeGamebookStore(entry);
        var editor = CreateEditor(store);
        var viewModel = new MainWindowViewModel(store, editor);

        await viewModel.SelectEntryAsync(entry.Id, TestContext.Current.CancellationToken);
        editor.Prose = "Revised prose.";

        var saved = await viewModel.SaveAsync(TestContext.Current.CancellationToken);

        Assert.True(saved);
        var persisted = Assert.Single(store.SavedEntries);
        Assert.Equal(
            ["Open the door", "Take the stairs"],
            persisted.Choices.Select(choice => choice.Text).ToArray());
        Assert.Equal(
            [firstTarget, secondTarget],
            persisted.Choices.Select(choice => choice.Target).ToArray());
        var reloaded = await store.LoadEntry(entry.Id, TestContext.Current.CancellationToken);
        Assert.Equal(
            [firstTarget, secondTarget],
            reloaded.Match(
                onSuccess: static value => value.Choices.Select(choice => choice.Target).ToArray(),
                onFailure: error => throw new XunitException(error.ToString())));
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

    [Fact]
    public async Task RefreshAsync_resets_an_unselected_new_entry_draft()
    {
        var store = new FakeGamebookStore(
            CreateEntry("Act A", "Chapter 1", "Scene East", "2A", "Existing entry."));
        var editor = CreateEditor(store);
        var viewModel = new MainWindowViewModel(store, editor);
        viewModel.NewEntry();
        editor.Act = "Act B";
        editor.Chapter = "Chapter 2";
        editor.Scene = "Scene West";
        editor.Code = "9";
        editor.Prose = "Unsaved draft.";

        await viewModel.RefreshAsync(TestContext.Current.CancellationToken);

        Assert.Null(viewModel.SelectedEntryId);
        Assert.False(editor.IsExistingEntry);
        Assert.Equal(string.Empty, editor.Act);
        Assert.Equal(string.Empty, editor.Chapter);
        Assert.Equal(string.Empty, editor.Scene);
        Assert.Equal(string.Empty, editor.Code);
        Assert.Equal(string.Empty, editor.Prose);
        Assert.False(editor.IsDirty);
    }

    [Fact]
    public async Task SelectEntryAsync_keeps_the_newer_selection_when_an_earlier_load_finishes_later()
    {
        var first = CreateEntry("Act A", "Chapter 1", "Scene East", "2A", "First entry.");
        var second = CreateEntry("Act A", "Chapter 1", "Scene East", "2B", "Second entry.");
        var store = new FakeGamebookStore(first, second);
        store.DelayLoad(first.Id);
        var editor = CreateEditor(store);
        var viewModel = new MainWindowViewModel(store, editor);

        var firstSelection = viewModel.SelectEntryAsync(first.Id, TestContext.Current.CancellationToken);
        await store.WaitForDelayedLoadToStartAsync(TestContext.Current.CancellationToken);

        await viewModel.SelectEntryAsync(second.Id, TestContext.Current.CancellationToken);
        store.ReleaseDelayedLoad();
        await firstSelection;

        Assert.Equal(second.Id, viewModel.SelectedEntryId);
        Assert.Equal("Second entry.", editor.Prose);
    }

    [Fact]
    public async Task RefreshAsync_does_not_override_an_in_flight_selection()
    {
        var first = CreateEntry("Act A", "Chapter 1", "Scene East", "2A", "First entry.");
        var second = CreateEntry("Act A", "Chapter 1", "Scene East", "2B", "Second entry.");
        var store = new FakeGamebookStore(first, second);
        var editor = CreateEditor(store);
        var viewModel = new MainWindowViewModel(store, editor);
        await viewModel.SelectEntryAsync(first.Id, TestContext.Current.CancellationToken);
        store.DelayLoad(second.Id);

        var secondSelection = viewModel.SelectEntryAsync(second.Id, TestContext.Current.CancellationToken);
        await store.WaitForDelayedLoadToStartAsync(TestContext.Current.CancellationToken);

        await viewModel.RefreshAsync(TestContext.Current.CancellationToken);
        store.ReleaseDelayedLoad();
        await secondSelection;

        Assert.Equal(second.Id, viewModel.SelectedEntryId);
        Assert.Equal("Second entry.", editor.Prose);
    }

    [Fact]
    public async Task RefreshAsync_does_not_allow_an_older_load_to_overwrite_a_newly_saved_entry()
    {
        var existing = CreateEntry("Act A", "Chapter 1", "Scene East", "2A", "Existing entry.");
        var store = new FakeGamebookStore(existing);
        var editor = CreateEditor(store);
        var viewModel = new MainWindowViewModel(store, editor);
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

        Assert.True(await viewModel.SaveAsync(TestContext.Current.CancellationToken));
        var savedId = CreateEntryId("Act A", "Chapter 1", "Scene East", "2B");
        Assert.Equal(savedId, viewModel.SelectedEntryId);
        Assert.Equal(["2A", "2B"], GetEntryCodes(viewModel).ToArray());

        store.ReleaseDelayedEntriesLoad();
        await olderRefresh;

        Assert.Equal(savedId, viewModel.SelectedEntryId);
        Assert.Equal(["2A", "2B"], GetEntryCodes(viewModel).ToArray());
    }

    [Fact]
    public async Task SaveAsync_does_not_override_a_selection_made_while_the_save_is_in_flight()
    {
        var first = CreateEntry("Act A", "Chapter 1", "Scene East", "2A", "First entry.");
        var second = CreateEntry("Act A", "Chapter 1", "Scene East", "2B", "Second entry.");
        var store = new FakeGamebookStore(first, second);
        var editor = CreateEditor(store);
        var viewModel = new MainWindowViewModel(store, editor);
        await viewModel.SelectEntryAsync(first.Id, TestContext.Current.CancellationToken);
        editor.Prose = "Updated first entry.";
        store.DelaySave();

        var save = viewModel.SaveAsync(TestContext.Current.CancellationToken);
        await store.WaitForDelayedSaveToStartAsync(TestContext.Current.CancellationToken);
        await viewModel.SelectEntryAsync(second.Id, TestContext.Current.CancellationToken);

        store.ReleaseDelayedSave();
        Assert.True(await save);

        Assert.Equal(second.Id, viewModel.SelectedEntryId);
        Assert.Equal("Second entry.", editor.Prose);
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

    private static IEnumerable<string> GetEntryCodes(MainWindowViewModel viewModel) =>
        viewModel.Acts.SelectMany(
            act => act.Children.SelectMany(
                chapter => chapter.Children.SelectMany(
                    scene => scene.Children.Select(entry => entry.Label))));
}

internal sealed class FakeGamebookStore(params Entry[] entries) : IGamebookStore
{
    private readonly Dictionary<EntryId, Entry> _entries = entries.ToDictionary(entry => entry.Id);
    private readonly Dictionary<EntryId, ImmutableArray<EntryReference>> _inboundReferences = [];
    private EntryId? _delayedLoadEntryId;
    private TaskCompletionSource? _delayedLoadStarted;
    private TaskCompletionSource? _delayedLoadReleased;
    private TaskCompletionSource? _delayedSaveStarted;
    private TaskCompletionSource? _delayedSaveReleased;
    private TaskCompletionSource? _delayedEntriesLoadStarted;
    private TaskCompletionSource? _delayedEntriesLoadReleased;
    private int _delayNextEntriesLoad;

    public List<Entry> SavedEntries { get; } = [];

    public List<EntryId> DeletedEntries { get; } = [];

    public EntryId? ConfiguredStartEntryId { get; set; }

    public Result<Unit, EditorError>? SaveResult { get; init; }

    public void Replace(params Entry[] entries)
    {
        _entries.Clear();

        foreach (var entry in entries)
        {
            _entries.Add(entry.Id, entry);
        }
    }

    public void SetInboundReferences(EntryId target, params EntryReference[] references) =>
        _inboundReferences[target] = references.ToImmutableArray();

    public void DelayLoad(EntryId id)
    {
        _delayedLoadEntryId = id;
        _delayedLoadStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _delayedLoadReleased = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    public Task WaitForDelayedLoadToStartAsync(CancellationToken ct) =>
        (_delayedLoadStarted ?? throw new InvalidOperationException("No delayed load was configured."))
        .Task.WaitAsync(ct);

    public void ReleaseDelayedLoad() =>
        (_delayedLoadReleased ?? throw new InvalidOperationException("No delayed load was configured."))
        .TrySetResult();

    public void DelayNextEntriesLoad()
    {
        _delayedEntriesLoadStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _delayedEntriesLoadReleased = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Volatile.Write(ref _delayNextEntriesLoad, 1);
    }

    public Task WaitForDelayedEntriesLoadToStartAsync(CancellationToken ct) =>
        (_delayedEntriesLoadStarted ?? throw new InvalidOperationException("No delayed entries load was configured."))
        .Task.WaitAsync(ct);

    public void ReleaseDelayedEntriesLoad() =>
        (_delayedEntriesLoadReleased ?? throw new InvalidOperationException("No delayed entries load was configured."))
        .TrySetResult();

    public void DelaySave()
    {
        _delayedSaveStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _delayedSaveReleased = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    public Task WaitForDelayedSaveToStartAsync(CancellationToken ct) =>
        (_delayedSaveStarted ?? throw new InvalidOperationException("No delayed save was configured."))
        .Task.WaitAsync(ct);

    public void ReleaseDelayedSave() =>
        (_delayedSaveReleased ?? throw new InvalidOperationException("No delayed save was configured."))
        .TrySetResult();

    public async Task<Result<Entry, EditorError>> LoadEntry(EntryId id, CancellationToken ct)
    {
        if (_delayedLoadEntryId is EntryId delayedLoadEntryId && id == delayedLoadEntryId)
        {
            _delayedLoadStarted!.TrySetResult();
            await _delayedLoadReleased!.Task.WaitAsync(ct);
        }

        return
            _entries.TryGetValue(id, out var entry)
                ? Result<Entry, EditorError>.Success(entry)
                : Result<Entry, EditorError>.Failure(new EntryDoesNotExist(id));
    }

    public Task<Result<ImmutableArray<EntryId>, EditorError>> GetEntryIds(CancellationToken ct) =>
        Task.FromResult(Result<ImmutableArray<EntryId>, EditorError>.Success(_entries.Keys.ToImmutableArray()));

    public Task<Result<Unit, EditorError>> CreateEntryIfAbsent(Entry entry, CancellationToken ct)
    {
        _entries.TryAdd(entry.Id, entry);
        return Task.FromResult(Result<Unit, EditorError>.Success(Unit.Value));
    }

    public async Task<Result<Unit, EditorError>> SaveEntry(Entry entry, CancellationToken ct)
    {
        SavedEntries.Add(entry);

        if (_delayedSaveStarted is not null && _delayedSaveReleased is not null)
        {
            _delayedSaveStarted.TrySetResult();
            await _delayedSaveReleased.Task.WaitAsync(ct);
        }

        if (SaveResult is { } result)
        {
            return result;
        }

        _entries[entry.Id] = entry;
        return Result<Unit, EditorError>.Success(Unit.Value);
    }

    public Task<Result<Unit, EditorError>> DeleteEntry(EntryId id, CancellationToken ct)
    {
        if (_inboundReferences.TryGetValue(id, out var references) && !references.IsEmpty)
        {
            return Task.FromResult(
                Result<Unit, EditorError>.Failure(new EntryHasInboundReferences(id, references)));
        }

        if (ConfiguredStartEntryId == id)
        {
            return Task.FromResult(
                Result<Unit, EditorError>.Failure(new EntryIsConfiguredStart(id)));
        }

        if (!_entries.Remove(id))
        {
            return Task.FromResult(
                Result<Unit, EditorError>.Failure(new EntryDoesNotExist(id)));
        }

        DeletedEntries.Add(id);
        return Task.FromResult(Result<Unit, EditorError>.Success(Unit.Value));
    }

    public async Task<Result<ImmutableArray<Entry>, EditorError>> LoadEntries(CancellationToken ct)
    {
        var entries = _entries.Values.ToImmutableArray();

        if (Interlocked.Exchange(ref _delayNextEntriesLoad, 0) != 0)
        {
            _delayedEntriesLoadStarted!.TrySetResult();
            await _delayedEntriesLoadReleased!.Task.WaitAsync(ct);
        }

        return Result<ImmutableArray<Entry>, EditorError>.Success(entries);
    }
}

internal sealed class FakeStartEntryStore : IGamebookStartEntryStore
{
    public Task<Result<Option<EntryId>, ReaderError>> LoadStartEntry(CancellationToken ct) =>
        Task.FromResult(Result<Option<EntryId>, ReaderError>.Success(Option<EntryId>.None()));

    public Task<Result<Option<EntryId>, ReaderError>> SaveStartEntry(Option<EntryId> startEntryId, CancellationToken ct) =>
        Task.FromResult(Result<Option<EntryId>, ReaderError>.Success(startEntryId));
}
