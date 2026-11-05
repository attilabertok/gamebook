using System.Collections.Immutable;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using Gamebook.Application.Authoring;
using Gamebook.Application.Authoring.Errors;
using Gamebook.Domain;
using Gamebook.Domain.Foundation;
using Gamebook.Domain.Ids;
using Gamebook.UI;

namespace Gamebook.Editor.ViewModels;

public sealed class EntryEditorViewModel : INotifyPropertyChanged
{
    private readonly EditorAuthoringService authoringService;
    private readonly IGamebookStore gamebookStore;
    private readonly ObservableCollection<ChoiceDraftViewModel> choices = [];

    private string act = string.Empty;
    private string chapter = string.Empty;
    private string scene = string.Empty;
    private string code = string.Empty;
    private string prose = string.Empty;
    private bool suppressUnsavedChangeTracking;
    private EntryDraftSnapshot savedDraft = EntryDraftSnapshot.Empty;
    private long loadVersion;
    private int editingLockCount;

    public EntryEditorViewModel(
        EditorAuthoringService authoringService,
        IGamebookStore gamebookStore)
    {
        this.authoringService = authoringService ?? throw new ArgumentNullException(nameof(authoringService));
        this.gamebookStore = gamebookStore ?? throw new ArgumentNullException(nameof(gamebookStore));
        Choices = new ReadOnlyObservableCollection<ChoiceDraftViewModel>(choices);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public event Action<EntryId>? TargetOpenRequested;

    public string Act
    {
        get => act;
        set => SetEditableProperty(ref act, value ?? string.Empty);
    }

    public string Chapter
    {
        get => chapter;
        set => SetEditableProperty(ref chapter, value ?? string.Empty);
    }

    public string Scene
    {
        get => scene;
        set => SetEditableProperty(ref scene, value ?? string.Empty);
    }

    public string Code
    {
        get => code;
        set => SetEditableProperty(ref code, value ?? string.Empty);
    }

    public string Prose
    {
        get => prose;
        set => SetEditableProperty(ref prose, value ?? string.Empty);
    }

    [SuppressMessage(WarningSuppression.Category, WarningSuppression.Rule.Sa1513, Justification = WarningSuppression.Reason)]
    [SuppressMessage(WarningSuppression.Category, WarningSuppression.Rule.Sa1500, Justification = WarningSuppression.Reason)]
    public string ErrorMessage
    {
        get;
        private set => SetProperty(ref field, value);
    } = string.Empty;

    public EntryId? CurrentEntryId
    {
        get;
        private set => SetProperty(ref field, value);
    }

    public bool IsExistingEntry
    {
        get;
        private set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(IsIdentityReadOnly));
            }
        }
    }

    public bool IsIdentityReadOnly => IsExistingEntry;

    public bool IsPlaceholder
    {
        get;
        private set => SetProperty(ref field, value);
    }

    public ReadOnlyObservableCollection<ChoiceDraftViewModel> Choices { get; }

    public bool IsDirty => !DraftsMatch(savedDraft, CaptureDraft());

    public bool HasUnsavedChanges => IsDirty;

    public bool IsEditingEnabled => Volatile.Read(ref editingLockCount) == 0;

    internal EditorAuthoringService AuthoringService => authoringService;

    public async Task LoadAsync(EntryId id, CancellationToken ct)
    {
        var loadVersion = Interlocked.Increment(ref this.loadVersion);
        var result = await gamebookStore.LoadEntry(id, ct);

        if (loadVersion != Volatile.Read(ref this.loadVersion))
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
        Interlocked.Increment(ref loadVersion);
        var wasDirty = IsDirty;
        suppressUnsavedChangeTracking = true;
        try
        {
            CurrentEntryId = null;
            IsExistingEntry = false;
            IsPlaceholder = false;
            SetProperty(ref act, string.Empty, nameof(Act));
            SetProperty(ref chapter, string.Empty, nameof(Chapter));
            SetProperty(ref scene, string.Empty, nameof(Scene));
            SetProperty(ref code, string.Empty, nameof(Code));
            SetProperty(ref prose, string.Empty, nameof(Prose));
            ErrorMessage = string.Empty;
            ReplaceChoices([]);
        }
        finally
        {
            suppressUnsavedChangeTracking = false;
            SetSavedDraft(CaptureDraft(), wasDirty);
        }
    }

    public async Task<bool> SaveAsync(CancellationToken ct)
    {
        var loadVersion = Volatile.Read(ref this.loadVersion);
        var command = new SaveEntryCommand(
            Act,
            Chapter,
            Scene,
            Code,
            Prose,
            [
                .. choices
                    .Select(choice => new SaveChoiceCommand(choice.Text, choice.Target))
            ]);
        var result = await authoringService.SaveEntryAsync(command, ct);

        return result.Match(
            onSuccess: entry =>
            {
                if (loadVersion == Volatile.Read(ref this.loadVersion))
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

        var result = await authoringService.DeleteEntryAsync(id, ct);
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

    public async Task<EntryPreview> CreatePreviewAsync(CancellationToken ct)
    {
        var result = await authoringService.LoadCharactersAsync(ct);
        var characters = result.Match(
            onSuccess: static value => value,
            onFailure: error => throw new InvalidOperationException(FormatError(error)));
        return CreatePreview(new CharacterPalette(characters));
    }

    public EntryPreview CreatePreview(CharacterPalette? palette = null)
    {
        palette ??= CharacterPalette.Empty;
        var paragraphs = EntryDraftParser.ParseParagraphs(Prose).Select(paragraph => paragraph.Text).ToImmutableArray();

        return new EntryPreview(
            paragraphs,
            [
                .. choices
                    .Select(choice => new PreviewChoice(choice.Text, choice.Target))
            ],
            [
                .. paragraphs.Select(paragraph => SpeakerTagParser
                    .Parse(paragraph)
                    .Select(line => new PreviewLine(line.Speaker, line.Text, palette.Resolve(line.Speaker)))
                    .ToImmutableArray())
            ]);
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
        if (!choices.Remove(choice))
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

        if (choices.Contains(choice))
        {
            choice.Target = target;
        }
    }

    public async Task<TargetPickerViewModel> CreateTargetPickerAsync(CancellationToken ct)
    {
        var result = await gamebookStore.GetEntryIds(ct);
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
        if (!choices.Contains(choice))
        {
            return false;
        }

        var result = await authoringService.CreatePlaceholderAsync(target, ct);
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

    public void RequestTargetOpen(ChoiceDraftViewModel choice)
    {
        ArgumentNullException.ThrowIfNull(choice);

        RequestTargetOpen(choice.Target);
    }

    public void RequestTargetOpen(PreviewChoice choice)
    {
        ArgumentNullException.ThrowIfNull(choice);

        RequestTargetOpen(choice.Target);
    }

    internal IDisposable DisableEditing()
    {
        if (Interlocked.Increment(ref editingLockCount) == 1)
        {
            OnPropertyChanged(nameof(IsEditingEnabled));
        }

        return new EditingLock(this);
    }

    private static string FormatError(EditorError error) =>
        error switch
        {
            EditorDatabaseFailure failure => failure.Message,
            InvalidEntryDraft invalidDraft => string.Join(Environment.NewLine, invalidDraft.Issues),
            EntryDoesNotExist missing => $"Entry {missing.Id.Format()} does not exist.",
            EntryAlreadyExists existing => $"Entry {existing.Id.Format()} already exists.",
            EntryHasInboundReferences blocked =>
                $"Cannot delete entry {blocked.Id.Format()} because it is referenced by other choices.",
            EntryIsConfiguredStart configuredStart =>
                $"Cannot delete configured start entry {configuredStart.Id.Format()}.",
            _ => error.ToString() ?? "Unknown editor error.",
        };

    private static bool DraftsMatch(EntryDraftSnapshot left, EntryDraftSnapshot right) =>
        left.Act == right.Act
        && left.Chapter == right.Chapter
        && left.Scene == right.Scene
        && left.Code == right.Code
        && left.Prose == right.Prose
        && left.Choices.SequenceEqual(right.Choices);

    private void LoadExistingEntry(Entry entry)
    {
        var wasDirty = IsDirty;
        suppressUnsavedChangeTracking = true;
        try
        {
            CurrentEntryId = entry.Id;
            IsExistingEntry = true;
            IsPlaceholder = entry.Paragraphs.IsEmpty;
            SetProperty(ref act, entry.Id.Act.Value, nameof(Act));
            SetProperty(ref chapter, entry.Id.Chapter.Value, nameof(Chapter));
            SetProperty(ref scene, entry.Id.Scene.Value, nameof(Scene));
            SetProperty(ref code, entry.Id.Code.Value, nameof(Code));
            SetProperty(ref prose, EntryDraftParser.FormatParagraphs(entry.Paragraphs), nameof(Prose));
            ReplaceChoices(entry.Choices.Select(choice => new ChoiceDraftViewModel
            {
                Text = choice.Text,
                Target = choice.Target,
            }));
            ErrorMessage = string.Empty;
        }
        finally
        {
            suppressUnsavedChangeTracking = false;
            SetSavedDraft(CaptureDraft(), wasDirty);
        }
    }

    private void RequestTargetOpen(EntryId? target)
    {
        if (target is EntryId targetId)
        {
            TargetOpenRequested?.Invoke(targetId);
        }
    }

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

        if (!suppressUnsavedChangeTracking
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
        foreach (var choice in this.choices)
        {
            choice.PropertyChanged -= OnChoicePropertyChanged;
        }

        this.choices.Clear();
        foreach (var choice in choices)
        {
            AddChoice(choice);
        }
    }

    private void AddChoice(ChoiceDraftViewModel choice)
    {
        choice.PropertyChanged += OnChoicePropertyChanged;
        choices.Add(choice);
    }

    private bool MoveChoice(ChoiceDraftViewModel choice, int offset)
    {
        ArgumentNullException.ThrowIfNull(choice);

        var index = choices.IndexOf(choice);
        var destination = index + offset;
        if (index < 0 || destination < 0 || destination >= choices.Count)
        {
            return false;
        }

        var wasDirty = IsDirty;
        choices.Move(index, destination);
        NotifyDirtyStateChange(wasDirty);
        return true;
    }

    private void OnChoicePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (suppressUnsavedChangeTracking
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
            [
                .. choices
                    .Select(choice => new SaveChoiceCommand(choice.Text, choice.Target))
            ]);

    private void SetSavedDraft(EntryDraftSnapshot savedDraft, bool wasDirty)
    {
        this.savedDraft = savedDraft;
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

    private void EnableEditing()
    {
        if (Interlocked.Decrement(ref editingLockCount) == 0)
        {
            OnPropertyChanged(nameof(IsEditingEnabled));
        }
    }

    private sealed class EditingLock(EntryEditorViewModel editor) : IDisposable
    {
        private EntryEditorViewModel? editor = editor;

        public void Dispose() => Interlocked.Exchange(ref editor, null)?.EnableEditing();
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
