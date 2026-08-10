using System.ComponentModel;
using System.Runtime.CompilerServices;
using Gamebook.Application.Authoring;
using Gamebook.Domain;

namespace Gamebook.Editor.ViewModels;

public sealed class MainWindowViewModel : INotifyPropertyChanged
{
    private readonly IGamebookStore _gamebookStore;
    private readonly EditorAuthoringService _authoringService;
    private IReadOnlyList<EntryTreeNodeViewModel> _acts = [];
    private EntryId? _selectedEntryId;
    private long _selectionVersion;
    private long _completedSelectionVersion;
    private long _refreshGeneration;

    public MainWindowViewModel(
        IGamebookStore gamebookStore,
        EntryEditorViewModel entryEditor)
    {
        _gamebookStore = gamebookStore ?? throw new ArgumentNullException(nameof(gamebookStore));
        EntryEditor = entryEditor ?? throw new ArgumentNullException(nameof(entryEditor));
        _authoringService = EntryEditor.AuthoringService;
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
        var refreshGeneration = Interlocked.Increment(ref _refreshGeneration);
        var result = await _gamebookStore.LoadEntries(ct);
        var entries = result.Match(
            onSuccess: static value => value,
            onFailure: error => throw new InvalidOperationException(FormatError(error)));

        var acts = BuildTree(entries);

        if (!IsCurrentRefresh(refreshGeneration))
        {
            return;
        }

        Acts = acts;

        var selectionVersion = Volatile.Read(ref _selectionVersion);
        if (selectionVersion != Volatile.Read(ref _completedSelectionVersion))
        {
            return;
        }

        if (SelectedEntryId is not EntryId selectedId)
        {
            EntryEditor.NewEntry();
            return;
        }

        if (selectionVersion == Volatile.Read(ref _selectionVersion))
        {
            if (entries.Any(entry => entry.Id == selectedId))
            {
                await EntryEditor.LoadAsync(selectedId, ct);
            }
            else
            {
                if (!IsCurrentRefresh(refreshGeneration))
                {
                    return;
                }

                SelectedEntryId = null;
                EntryEditor.NewEntry();
            }
        }
    }

    public async Task RefreshTreeAsync(CancellationToken ct)
    {
        var refreshGeneration = Interlocked.Increment(ref _refreshGeneration);
        var result = await _gamebookStore.LoadEntries(ct);
        var entries = result.Match(
            onSuccess: static value => value,
            onFailure: error => throw new InvalidOperationException(FormatError(error)));

        if (IsCurrentRefresh(refreshGeneration))
        {
            Acts = BuildTree(entries);
        }
    }

    public async Task<bool> SelectEntryAsync(EntryId id, CancellationToken ct)
    {
        var selectionVersion = Interlocked.Increment(ref _selectionVersion);

        try
        {
            await EntryEditor.LoadAsync(id, ct);

            if (selectionVersion == Volatile.Read(ref _selectionVersion))
            {
                SelectedEntryId = id;
                return true;
            }

            return false;
        }
        finally
        {
            if (selectionVersion == Volatile.Read(ref _selectionVersion))
            {
                Volatile.Write(ref _completedSelectionVersion, selectionVersion);
            }
        }
    }

    public void NewEntry()
    {
        var selectionVersion = Interlocked.Increment(ref _selectionVersion);
        Volatile.Write(ref _completedSelectionVersion, selectionVersion);
        SelectedEntryId = null;
        EntryEditor.NewEntry();
    }

    public async Task<bool> SaveAsync(CancellationToken ct)
    {
        var selectionVersion = Volatile.Read(ref _selectionVersion);
        if (!await EntryEditor.SaveAsync(ct))
        {
            return false;
        }

        if (selectionVersion == Volatile.Read(ref _selectionVersion))
        {
            SelectedEntryId = EntryEditor.CurrentEntryId;
        }

        await RefreshAsync(ct);
        return true;
    }

    public async Task<ValidationResultsViewModel?> ValidateGamebookAsync(
        Func<TargetPickerViewModel, CancellationToken, Task<EntryId?>> requestStartEntryAsync,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(requestStartEntryAsync);

        var initialResult = await _authoringService.ValidateGamebookAsync(Option<EntryId>.None(), ct);
        var startSelectionRequired = initialResult.Match(
            onSuccess: static _ => false,
            onFailure: static error => error is StartEntrySelectionRequired);

        if (!startSelectionRequired)
        {
            return initialResult.Match(
                onSuccess: static issues => new ValidationResultsViewModel(issues),
                onFailure: error => throw new InvalidOperationException(FormatError(error)));
        }

        var picker = await CreateValidationStartPickerAsync(ct);
        var selectedStartEntryId = await requestStartEntryAsync(picker, ct);
        if (selectedStartEntryId is not { } startEntryId)
        {
            return null;
        }

        var validationResult = await _authoringService.ValidateGamebookAsync(
            Option<EntryId>.Some(startEntryId),
            ct);
        return validationResult.Match(
            onSuccess: static issues => new ValidationResultsViewModel(issues),
            onFailure: error => throw new InvalidOperationException(FormatError(error)));
    }

    private async Task<TargetPickerViewModel> CreateValidationStartPickerAsync(CancellationToken ct)
    {
        var result = await _gamebookStore.GetEntryIds(ct);
        return result.Match(
            onSuccess: static entryIds => new TargetPickerViewModel(
                entryIds,
                allowPlaceholderCreation: false),
            onFailure: error => throw new InvalidOperationException(FormatError(error)));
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

    private bool IsCurrentRefresh(long refreshGeneration) =>
        refreshGeneration == Volatile.Read(ref _refreshGeneration);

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
