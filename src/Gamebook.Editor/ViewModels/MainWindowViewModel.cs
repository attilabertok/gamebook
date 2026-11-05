using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using Gamebook.Application.Authoring;
using Gamebook.Application.Authoring.Errors;
using Gamebook.Domain;
using Gamebook.Domain.Foundation;
using Gamebook.Domain.Ids;

namespace Gamebook.Editor.ViewModels;

public sealed class MainWindowViewModel : INotifyPropertyChanged
{
    private readonly IGamebookStore gamebookStore;
    private readonly EditorAuthoringService authoringService;
    private long selectionVersion;
    private long completedSelectionVersion;
    private long refreshGeneration;

    public MainWindowViewModel(
        IGamebookStore gamebookStore,
        EntryEditorViewModel entryEditor,
        CharactersViewModel characters)
    {
        this.gamebookStore = gamebookStore ?? throw new ArgumentNullException(nameof(gamebookStore));
        EntryEditor = entryEditor ?? throw new ArgumentNullException(nameof(entryEditor));
        Characters = characters ?? throw new ArgumentNullException(nameof(characters));
        authoringService = EntryEditor.AuthoringService;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public EntryEditorViewModel EntryEditor { get; }

    public CharactersViewModel Characters { get; }

    [SuppressMessage(WarningSuppression.Category, WarningSuppression.Rule.Sa1513, Justification = WarningSuppression.Reason)]
    [SuppressMessage(WarningSuppression.Category, WarningSuppression.Rule.Sa1500, Justification = WarningSuppression.Reason)]
    public IReadOnlyList<EntryTreeNodeViewModel> Acts
    {
        get;
        private set => SetProperty(ref field, value);
    } = [];

    public EntryId? SelectedEntryId
    {
        get;
        private set => SetProperty(ref field, value);
    }

    public async Task RefreshAsync(CancellationToken ct)
    {
        var refreshGeneration = Interlocked.Increment(ref this.refreshGeneration);
        var result = await gamebookStore.LoadEntries(ct);
        var entries = result.Match(
            onSuccess: static value => value,
            onFailure: error => throw new InvalidOperationException(FormatError(error)));

        var acts = BuildTree(entries);

        if (!IsCurrentRefresh(refreshGeneration))
        {
            return;
        }

        Acts = acts;

        var selectionVersion = Volatile.Read(ref this.selectionVersion);
        if (selectionVersion != Volatile.Read(ref completedSelectionVersion))
        {
            return;
        }

        if (SelectedEntryId is not { } selectedId)
        {
            EntryEditor.NewEntry();
            return;
        }

        if (selectionVersion == Volatile.Read(ref this.selectionVersion))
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
        var refreshGeneration = Interlocked.Increment(ref this.refreshGeneration);
        var result = await gamebookStore.LoadEntries(ct);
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
        var selectionVersion = Interlocked.Increment(ref this.selectionVersion);

        try
        {
            await EntryEditor.LoadAsync(id, ct);

            if (selectionVersion != Volatile.Read(ref this.selectionVersion))
            {
                return false;
            }

            SelectedEntryId = id;
            return true;
        }
        finally
        {
            if (selectionVersion == Volatile.Read(ref this.selectionVersion))
            {
                Volatile.Write(ref completedSelectionVersion, selectionVersion);
            }
        }
    }

    public void NewEntry()
    {
        var selectionVersion = Interlocked.Increment(ref this.selectionVersion);
        Volatile.Write(ref completedSelectionVersion, selectionVersion);
        SelectedEntryId = null;
        EntryEditor.NewEntry();
    }

    public async Task<bool> SaveAsync(CancellationToken ct)
    {
        var selectionVersion = Volatile.Read(ref this.selectionVersion);
        if (!await EntryEditor.SaveAsync(ct))
        {
            return false;
        }

        if (selectionVersion == Volatile.Read(ref this.selectionVersion))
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

        var initialResult = await authoringService.ValidateGamebookAsync(Option<EntryId>.None(), ct);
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

        var validationResult = await authoringService.ValidateGamebookAsync(
            Option<EntryId>.Some(startEntryId),
            ct);
        return validationResult.Match(
            onSuccess: static issues => new ValidationResultsViewModel(issues),
            onFailure: error => throw new InvalidOperationException(FormatError(error)));
    }

    private static IReadOnlyList<EntryTreeNodeViewModel> BuildTree(IEnumerable<Entry> entries) =>
    [
        .. entries
            .OrderBy(entry => entry.Id.Act.Value, StringComparer.Ordinal)
            .GroupBy(entry => entry.Id.Act.Value, StringComparer.Ordinal)
            .Select(act => new EntryTreeNodeViewModel(
                act.Key,
                [
                    .. act
                        .OrderBy(entry => entry.Id.Chapter.Value, StringComparer.Ordinal)
                        .GroupBy(entry => entry.Id.Chapter.Value, StringComparer.Ordinal)
                        .Select(chapter => new EntryTreeNodeViewModel(
                            chapter.Key,
                            [
                                .. chapter
                                    .OrderBy(entry => entry.Id.Scene.Value, StringComparer.Ordinal)
                                    .GroupBy(entry => entry.Id.Scene.Value, StringComparer.Ordinal)
                                    .Select(scene => new EntryTreeNodeViewModel(
                                        scene.Key,
                                        [
                                            .. scene
                                                .OrderBy(entry => entry.Id.Code.Value, StringComparer.Ordinal)
                                                .Select(entry => new EntryTreeNodeViewModel(
                                                    entry.Id.Code.Value,
                                                    [],
                                                    entry.Id,
                                                    entry.Paragraphs.IsEmpty))
                                        ]))
                            ]))
                ]))
    ];

    private static string FormatError(EditorError error) =>
        error is EditorDatabaseFailure failure
            ? failure.Message
            : error.ToString() ?? "Unknown editor error.";

    private async Task<TargetPickerViewModel> CreateValidationStartPickerAsync(CancellationToken ct)
    {
        var result = await gamebookStore.GetEntryIds(ct);
        return result.Match(
            onSuccess: static entryIds => new TargetPickerViewModel(
                entryIds,
                allowPlaceholderCreation: false),
            onFailure: error => throw new InvalidOperationException(FormatError(error)));
    }

    private bool IsCurrentRefresh(long refreshGeneration) =>
        refreshGeneration == Volatile.Read(ref this.refreshGeneration);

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
