using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Collections.Immutable;
using System.Collections.ObjectModel;
using Avalonia.Controls;
using Gamebook.Application.Authoring;
using Gamebook.Domain;
using Gamebook.Editor.Services;

namespace Gamebook.Editor.ViewModels;

public sealed class EntryEditorViewModel : INotifyPropertyChanged
{
    private readonly EditorAuthoringService _authoringService;
    private readonly IGamebookStore _gamebookStore;
    private string _act = string.Empty;
    private string _chapter = string.Empty;
    private string _scene = string.Empty;
    private string _code = string.Empty;
    private string _prose = string.Empty;
    private string _errorMessage = string.Empty;
    private EntryId? _currentEntryId;
    private bool _isExistingEntry;
    private bool _isPlaceholder;
    private bool _suppressUnsavedChangeTracking;
    private readonly ObservableCollection<ChoiceDraftViewModel> _choices = [];
    private readonly ReadOnlyObservableCollection<ChoiceDraftViewModel> _readOnlyChoices;
    private EntryDraftSnapshot _savedDraft = EntryDraftSnapshot.Empty;
    private long _loadVersion;
    private int _editingLockCount;

    public EntryEditorViewModel(
        EditorAuthoringService authoringService,
        IGamebookStore gamebookStore)
    {
        _authoringService = authoringService ?? throw new ArgumentNullException(nameof(authoringService));
        _gamebookStore = gamebookStore ?? throw new ArgumentNullException(nameof(gamebookStore));
        _readOnlyChoices = new ReadOnlyObservableCollection<ChoiceDraftViewModel>(_choices);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Act
    {
        get => _act;
        set => SetEditableProperty(ref _act, value ?? string.Empty);
    }

    public string Chapter
    {
        get => _chapter;
        set => SetEditableProperty(ref _chapter, value ?? string.Empty);
    }

    public string Scene
    {
        get => _scene;
        set => SetEditableProperty(ref _scene, value ?? string.Empty);
    }

    public string Code
    {
        get => _code;
        set => SetEditableProperty(ref _code, value ?? string.Empty);
    }

    public string Prose
    {
        get => _prose;
        set => SetEditableProperty(ref _prose, value ?? string.Empty);
    }

    public string ErrorMessage
    {
        get => _errorMessage;
        private set => SetProperty(ref _errorMessage, value);
    }

    public EntryId? CurrentEntryId
    {
        get => _currentEntryId;
        private set => SetProperty(ref _currentEntryId, value);
    }

    public bool IsExistingEntry
    {
        get => _isExistingEntry;
        private set
        {
            if (SetProperty(ref _isExistingEntry, value))
            {
                OnPropertyChanged(nameof(IsIdentityReadOnly));
            }
        }
    }

    public bool IsIdentityReadOnly => IsExistingEntry;

    public bool IsPlaceholder
    {
        get => _isPlaceholder;
        private set => SetProperty(ref _isPlaceholder, value);
    }

    public ReadOnlyObservableCollection<ChoiceDraftViewModel> Choices => _readOnlyChoices;

    public bool IsDirty => !DraftsMatch(_savedDraft, CaptureDraft());

    public bool HasUnsavedChanges => IsDirty;

    public bool IsEditingEnabled => Volatile.Read(ref _editingLockCount) == 0;

    internal EditorAuthoringService AuthoringService => _authoringService;

    internal IDisposable DisableEditing()
    {
        if (Interlocked.Increment(ref _editingLockCount) == 1)
        {
            OnPropertyChanged(nameof(IsEditingEnabled));
        }

        return new EditingLock(this);
    }

    public async Task LoadAsync(EntryId id, CancellationToken ct)
    {
        var loadVersion = Interlocked.Increment(ref _loadVersion);
        var result = await _gamebookStore.LoadEntry(id, ct);

        if (loadVersion != Volatile.Read(ref _loadVersion))
        {
            return;
        }

        _ = result.Match(
            onSuccess: entry =>
            {
                LoadExistingEntry(entry);
                return Unit.Value;
            },
            onFailure: error => throw new InvalidOperationException(FormatError(error)));
    }

    public void NewEntry()
    {
        Interlocked.Increment(ref _loadVersion);
        var wasDirty = IsDirty;
        _suppressUnsavedChangeTracking = true;
        try
        {
            CurrentEntryId = null;
            IsExistingEntry = false;
            IsPlaceholder = false;
            SetProperty(ref _act, string.Empty, nameof(Act));
            SetProperty(ref _chapter, string.Empty, nameof(Chapter));
            SetProperty(ref _scene, string.Empty, nameof(Scene));
            SetProperty(ref _code, string.Empty, nameof(Code));
            SetProperty(ref _prose, string.Empty, nameof(Prose));
            ErrorMessage = string.Empty;
            ReplaceChoices([]);
        }
        finally
        {
            _suppressUnsavedChangeTracking = false;
            SetSavedDraft(CaptureDraft(), wasDirty);
        }
    }

    public async Task<bool> SaveAsync(CancellationToken ct)
    {
        var loadVersion = Volatile.Read(ref _loadVersion);
        var command = new SaveEntryCommand(
            Act,
            Chapter,
            Scene,
            Code,
            Prose,
            _choices
                .Select(choice => new SaveChoiceCommand(choice.Text, choice.Target))
                .ToImmutableArray());
        var result = await _authoringService.SaveEntryAsync(command, ct);

        return result.Match(
            onSuccess: entry =>
            {
                if (loadVersion == Volatile.Read(ref _loadVersion))
                {
                    LoadExistingEntry(entry);
                }

                return true;
            },
            onFailure: error =>
            {
                ErrorMessage = FormatError(error);
                return false;
            });
    }

    public async Task<Result<Unit, EditorError>> DeleteAsync(CancellationToken ct)
    {
        if (CurrentEntryId is not EntryId id)
        {
            throw new InvalidOperationException("There is no saved entry to delete.");
        }

        var result = await _authoringService.DeleteEntryAsync(id, ct);
        _ = result.Match(
            onSuccess: _ =>
            {
                ErrorMessage = string.Empty;
                return Unit.Value;
            },
            onFailure: error =>
            {
                ErrorMessage = FormatError(error);
                return Unit.Value;
            });

        return result;
    }

    public EntryPreview CreatePreview() =>
        new(
            EntryDraftParser
                .ParseParagraphs(Prose)
                .Select(paragraph => paragraph.Text)
                .ToImmutableArray(),
            _choices
                .Select(choice => new PreviewChoice(choice.Text, choice.Target))
                .ToImmutableArray());

    private void LoadExistingEntry(Entry entry)
    {
        var wasDirty = IsDirty;
        _suppressUnsavedChangeTracking = true;
        try
        {
            CurrentEntryId = entry.Id;
            IsExistingEntry = true;
            IsPlaceholder = entry.Paragraphs.IsEmpty;
            SetProperty(ref _act, entry.Id.Act.Value, nameof(Act));
            SetProperty(ref _chapter, entry.Id.Chapter.Value, nameof(Chapter));
            SetProperty(ref _scene, entry.Id.Scene.Value, nameof(Scene));
            SetProperty(ref _code, entry.Id.Code.Value, nameof(Code));
            SetProperty(ref _prose, EntryDraftParser.FormatParagraphs(entry.Paragraphs), nameof(Prose));
            ReplaceChoices(entry.Choices.Select(choice => new ChoiceDraftViewModel
            {
                Text = choice.Text,
                Target = choice.Target
            }));
            ErrorMessage = string.Empty;
        }
        finally
        {
            _suppressUnsavedChangeTracking = false;
            SetSavedDraft(CaptureDraft(), wasDirty);
        }
    }

    public ChoiceDraftViewModel AddChoice()
    {
        var wasDirty = IsDirty;
        var choice = new ChoiceDraftViewModel();
        AddChoice(choice);
        NotifyDirtyStateChange(wasDirty);
        return choice;
    }

    public bool RemoveChoice(ChoiceDraftViewModel choice)
    {
        ArgumentNullException.ThrowIfNull(choice);

        var wasDirty = IsDirty;
        if (!_choices.Remove(choice))
        {
            return false;
        }

        choice.PropertyChanged -= OnChoicePropertyChanged;
        NotifyDirtyStateChange(wasDirty);
        return true;
    }

    public bool MoveChoiceUp(ChoiceDraftViewModel choice) => MoveChoice(choice, -1);

    public bool MoveChoiceDown(ChoiceDraftViewModel choice) => MoveChoice(choice, 1);

    public void SetChoiceTarget(ChoiceDraftViewModel choice, EntryId? target)
    {
        ArgumentNullException.ThrowIfNull(choice);

        if (_choices.Contains(choice))
        {
            choice.Target = target;
        }
    }

    public async Task<TargetPickerViewModel> CreateTargetPickerAsync(CancellationToken ct)
    {
        var result = await _gamebookStore.GetEntryIds(ct);
        return result.Match(
            onSuccess: static entryIds => new TargetPickerViewModel(entryIds),
            onFailure: error => throw new InvalidOperationException(FormatError(error)));
    }

    public async Task<bool> CreateMissingTargetAsync(
        ChoiceDraftViewModel choice,
        EntryId target,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(choice);
        if (!_choices.Contains(choice))
        {
            return false;
        }

        var result = await _authoringService.CreatePlaceholderAsync(target, ct);
        return result.Match(
            onSuccess: _ =>
            {
                SetChoiceTarget(choice, target);
                return true;
            },
            onFailure: error =>
            {
                ErrorMessage = FormatError(error);
                return false;
            });
    }

    public Task<bool> OpenTargetAsync(
        ChoiceDraftViewModel choice,
        EditorNavigationService navigation,
        Func<EntryId, CancellationToken, Task<bool>> loadEntryAsync,
        Func<CancellationToken, Task<bool>> saveAsync,
        Window? owner,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(choice);
        ArgumentNullException.ThrowIfNull(navigation);
        ArgumentNullException.ThrowIfNull(loadEntryAsync);
        ArgumentNullException.ThrowIfNull(saveAsync);

        return choice.Target is EntryId target
            ? navigation.NavigateToAsync(target, loadEntryAsync, saveAsync, owner, ct)
            : Task.FromResult(false);
    }

    public Task<bool> OpenPreviewChoiceAsync(
        PreviewChoice choice,
        EditorNavigationService navigation,
        Func<EntryId, CancellationToken, Task<bool>> loadEntryAsync,
        Func<CancellationToken, Task<bool>> saveAsync,
        Window? owner,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(choice);
        ArgumentNullException.ThrowIfNull(navigation);
        ArgumentNullException.ThrowIfNull(loadEntryAsync);
        ArgumentNullException.ThrowIfNull(saveAsync);

        return choice.Target is EntryId target
            ? navigation.NavigateToAsync(target, loadEntryAsync, saveAsync, owner, ct)
            : Task.FromResult(false);
    }

    private static string FormatError(EditorError error) =>
        error switch
        {
            EditorDatabaseFailure failure => failure.Message,
            InvalidEntryDraft invalidDraft => string.Join(Environment.NewLine, invalidDraft.Issues),
            EntryDoesNotExist missing => $"Entry {FormatEntryId(missing.Id)} does not exist.",
            EntryAlreadyExists existing => $"Entry {FormatEntryId(existing.Id)} already exists.",
            EntryHasInboundReferences blocked =>
                $"Cannot delete entry {FormatEntryId(blocked.Id)} because it is referenced by other choices.",
            EntryIsConfiguredStart configuredStart =>
                $"Cannot delete configured start entry {FormatEntryId(configuredStart.Id)}.",
            _ => error.ToString() ?? "Unknown editor error."
        };

    private static string FormatEntryId(EntryId id) =>
        $"{id.Act.Value}/{id.Chapter.Value}/{id.Scene.Value}/{id.Code.Value}";

    private bool SetEditableProperty<T>(
        ref T field,
        T value,
        [CallerMemberName] string? propertyName = null) =>
        IsEditingEnabled && SetProperty(ref field, value, propertyName);

    private bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        var wasDirty = IsDirty;
        field = value;
        OnPropertyChanged(propertyName);

        if (!_suppressUnsavedChangeTracking
            && propertyName is nameof(Act)
                or nameof(Chapter)
                or nameof(Scene)
                or nameof(Code)
                or nameof(Prose))
        {
            NotifyDirtyStateChange(wasDirty);
        }

        return true;
    }

    private void ReplaceChoices(IEnumerable<ChoiceDraftViewModel> choices)
    {
        foreach (var choice in _choices)
        {
            choice.PropertyChanged -= OnChoicePropertyChanged;
        }

        _choices.Clear();
        foreach (var choice in choices)
        {
            AddChoice(choice);
        }
    }

    private void AddChoice(ChoiceDraftViewModel choice)
    {
        choice.PropertyChanged += OnChoicePropertyChanged;
        _choices.Add(choice);
    }

    private bool MoveChoice(ChoiceDraftViewModel choice, int offset)
    {
        ArgumentNullException.ThrowIfNull(choice);

        var index = _choices.IndexOf(choice);
        var destination = index + offset;
        if (index < 0 || destination < 0 || destination >= _choices.Count)
        {
            return false;
        }

        var wasDirty = IsDirty;
        _choices.Move(index, destination);
        NotifyDirtyStateChange(wasDirty);
        return true;
    }

    private void OnChoicePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_suppressUnsavedChangeTracking
            || e.PropertyName is not nameof(ChoiceDraftViewModel.Text)
                and not nameof(ChoiceDraftViewModel.Target))
        {
            return;
        }

        OnPropertyChanged(nameof(IsDirty));
        OnPropertyChanged(nameof(HasUnsavedChanges));
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

    private EntryDraftSnapshot CaptureDraft() =>
        new(
            Act,
            Chapter,
            Scene,
            Code,
            Prose,
            _choices
                .Select(choice => new SaveChoiceCommand(choice.Text, choice.Target))
                .ToImmutableArray());

    private void SetSavedDraft(EntryDraftSnapshot savedDraft, bool wasDirty)
    {
        _savedDraft = savedDraft;
        NotifyDirtyStateChange(wasDirty);
    }

    private void NotifyDirtyStateChange(bool wasDirty)
    {
        if (wasDirty == IsDirty)
        {
            return;
        }

        OnPropertyChanged(nameof(IsDirty));
        OnPropertyChanged(nameof(HasUnsavedChanges));
    }

    private static bool DraftsMatch(EntryDraftSnapshot left, EntryDraftSnapshot right) =>
        left.Act == right.Act
        && left.Chapter == right.Chapter
        && left.Scene == right.Scene
        && left.Code == right.Code
        && left.Prose == right.Prose
        && left.Choices.SequenceEqual(right.Choices);

    private void EnableEditing()
    {
        if (Interlocked.Decrement(ref _editingLockCount) == 0)
        {
            OnPropertyChanged(nameof(IsEditingEnabled));
        }
    }

    private sealed class EditingLock(EntryEditorViewModel editor) : IDisposable
    {
        private EntryEditorViewModel? _editor = editor;

        public void Dispose() => Interlocked.Exchange(ref _editor, null)?.EnableEditing();
    }

    private sealed record EntryDraftSnapshot(
        string Act,
        string Chapter,
        string Scene,
        string Code,
        string Prose,
        ImmutableArray<SaveChoiceCommand> Choices)
    {
        public static EntryDraftSnapshot Empty { get; } = new(
            string.Empty,
            string.Empty,
            string.Empty,
            string.Empty,
            string.Empty,
            ImmutableArray<SaveChoiceCommand>.Empty);
    }
}

public sealed record EntryPreview(
    ImmutableArray<string> Paragraphs,
    ImmutableArray<PreviewChoice> Choices);

public sealed record PreviewChoice(string Text, EntryId? Target);
