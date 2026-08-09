using System.ComponentModel;
using System.Runtime.CompilerServices;
using Gamebook.Application.Authoring;
using Gamebook.Domain;

namespace Gamebook.Editor.ViewModels;

public sealed class MainWindowViewModel : INotifyPropertyChanged
{
    private readonly IGamebookStore _gamebookStore;
    private IReadOnlyList<EntryTreeNodeViewModel> _acts = [];
    private EntryId? _selectedEntryId;

    public MainWindowViewModel(
        IGamebookStore gamebookStore,
        EntryEditorViewModel entryEditor)
    {
        _gamebookStore = gamebookStore ?? throw new ArgumentNullException(nameof(gamebookStore));
        EntryEditor = entryEditor ?? throw new ArgumentNullException(nameof(entryEditor));
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public EntryEditorViewModel EntryEditor { get; }

    public IReadOnlyList<EntryTreeNodeViewModel> Acts
    {
        get => _acts;
        private set => SetProperty(ref _acts, value);
    }

    public EntryId? SelectedEntryId
    {
        get => _selectedEntryId;
        private set => SetProperty(ref _selectedEntryId, value);
    }

    public async Task RefreshAsync(CancellationToken ct)
    {
        var result = await _gamebookStore.LoadEntries(ct);
        var entries = result.Match(
            onSuccess: static value => value,
            onFailure: error => throw new InvalidOperationException(FormatError(error)));

        Acts = BuildTree(entries);

        if (SelectedEntryId is EntryId selectedId)
        {
            if (entries.Any(entry => entry.Id == selectedId))
            {
                await EntryEditor.LoadAsync(selectedId, ct);
            }
            else
            {
                SelectedEntryId = null;
            }
        }
    }

    public async Task SelectEntryAsync(EntryId id, CancellationToken ct)
    {
        await EntryEditor.LoadAsync(id, ct);
        SelectedEntryId = id;
    }

    public void NewEntry()
    {
        SelectedEntryId = null;
        EntryEditor.NewEntry();
    }

    public async Task<bool> SaveAsync(CancellationToken ct)
    {
        if (!await EntryEditor.SaveAsync(ct))
        {
            return false;
        }

        SelectedEntryId = EntryEditor.CurrentEntryId;
        await RefreshAsync(ct);
        return true;
    }

    private static IReadOnlyList<EntryTreeNodeViewModel> BuildTree(IEnumerable<Entry> entries) =>
        entries
            .OrderBy(entry => entry.Id.Act.Value, StringComparer.Ordinal)
            .GroupBy(entry => entry.Id.Act.Value, StringComparer.Ordinal)
            .Select(
                act => new EntryTreeNodeViewModel(
                    act.Key,
                    act
                        .OrderBy(entry => entry.Id.Chapter.Value, StringComparer.Ordinal)
                        .GroupBy(entry => entry.Id.Chapter.Value, StringComparer.Ordinal)
                        .Select(
                            chapter => new EntryTreeNodeViewModel(
                                chapter.Key,
                                chapter
                                    .OrderBy(entry => entry.Id.Scene.Value, StringComparer.Ordinal)
                                    .GroupBy(entry => entry.Id.Scene.Value, StringComparer.Ordinal)
                                    .Select(
                                        scene => new EntryTreeNodeViewModel(
                                            scene.Key,
                                            scene
                                                .OrderBy(entry => entry.Id.Code.Value, StringComparer.Ordinal)
                                                .Select(
                                                    entry => new EntryTreeNodeViewModel(
                                                        entry.Id.Code.Value,
                                                        [],
                                                        entry.Id,
                                                        entry.Paragraphs.IsEmpty))
                                                .ToArray()))
                                    .ToArray()))
                        .ToArray()))
            .ToArray();

    private static string FormatError(EditorError error) =>
        error is EditorDatabaseFailure failure
            ? failure.Message
            : error.ToString() ?? "Unknown editor error.";

    private bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        return true;
    }
}

public sealed record EntryTreeNodeViewModel(
    string Label,
    IReadOnlyList<EntryTreeNodeViewModel> Children,
    EntryId? EntryId = null,
    bool IsPlaceholder = false);
