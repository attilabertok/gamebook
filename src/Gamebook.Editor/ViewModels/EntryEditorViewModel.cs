using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Collections.Immutable;
using Gamebook.Application.Authoring;
using Gamebook.Domain;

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
    private ImmutableArray<SaveChoiceCommand> _loadedChoices = ImmutableArray<SaveChoiceCommand>.Empty;
    private EntryDraftSnapshot _savedDraft = EntryDraftSnapshot.Empty;
    private long _loadVersion;

    public EntryEditorViewModel(
        EditorAuthoringService authoringService,
        IGamebookStore gamebookStore)
    {
        _authoringService = authoringService ?? throw new ArgumentNullException(nameof(authoringService));
        _gamebookStore = gamebookStore ?? throw new ArgumentNullException(nameof(gamebookStore));
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Act
    {
        get => _act;
        set => SetProperty(ref _act, value ?? string.Empty);
    }

    public string Chapter
    {
        get => _chapter;
        set => SetProperty(ref _chapter, value ?? string.Empty);
    }

    public string Scene
    {
        get => _scene;
        set => SetProperty(ref _scene, value ?? string.Empty);
    }

    public string Code
    {
        get => _code;
        set => SetProperty(ref _code, value ?? string.Empty);
    }

    public string Prose
    {
        get => _prose;
        set => SetProperty(ref _prose, value ?? string.Empty);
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

    public bool IsDirty => !DraftsMatch(_savedDraft, CaptureDraft());

    public bool HasUnsavedChanges => IsDirty;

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
            Act = string.Empty;
            Chapter = string.Empty;
            Scene = string.Empty;
            Code = string.Empty;
            Prose = string.Empty;
            ErrorMessage = string.Empty;
            _loadedChoices = ImmutableArray<SaveChoiceCommand>.Empty;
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
            _loadedChoices);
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

    private void LoadExistingEntry(Entry entry)
    {
        var wasDirty = IsDirty;
        _suppressUnsavedChangeTracking = true;
        try
        {
            CurrentEntryId = entry.Id;
            IsExistingEntry = true;
            IsPlaceholder = entry.Paragraphs.IsEmpty;
            Act = entry.Id.Act.Value;
            Chapter = entry.Id.Chapter.Value;
            Scene = entry.Id.Scene.Value;
            Code = entry.Id.Code.Value;
            Prose = EntryDraftParser.FormatParagraphs(entry.Paragraphs);
            _loadedChoices = entry.Choices
                .Select(choice => new SaveChoiceCommand(choice.Text, choice.Target))
                .ToImmutableArray();
            ErrorMessage = string.Empty;
        }
        finally
        {
            _suppressUnsavedChangeTracking = false;
            SetSavedDraft(CaptureDraft(), wasDirty);
        }
    }

    private static string FormatError(EditorError error) =>
        error switch
        {
            EditorDatabaseFailure failure => failure.Message,
            InvalidEntryDraft invalidDraft => string.Join(Environment.NewLine, invalidDraft.Issues),
            EntryDoesNotExist missing => $"Entry {FormatEntryId(missing.Id)} does not exist.",
            EntryAlreadyExists existing => $"Entry {FormatEntryId(existing.Id)} already exists.",
            _ => error.ToString() ?? "Unknown editor error."
        };

    private static string FormatEntryId(EntryId id) =>
        $"{id.Act.Value}/{id.Chapter.Value}/{id.Scene.Value}/{id.Code.Value}";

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

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

    private EntryDraftSnapshot CaptureDraft() =>
        new(Act, Chapter, Scene, Code, Prose, _loadedChoices);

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
