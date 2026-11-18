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
using Microsoft.Extensions.Logging;

namespace Gamebook.Editor.ViewModels;

public sealed partial class EntryEditorViewModel : INotifyPropertyChanged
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
    private ImmutableArray<EntryId> knownLocations = [];
    private ImmutableArray<EditorFieldError> fieldErrors = [];

    public EntryEditorViewModel(
        EditorAuthoringService authoringService,
        IGamebookStore gamebookStore,
        ILogger<EntryEditorViewModel>? logger = null)
    {
        this.authoringService = authoringService ?? throw new ArgumentNullException(nameof(authoringService));
        this.gamebookStore = gamebookStore ?? throw new ArgumentNullException(nameof(gamebookStore));
        this.logger = ResolveLogger(logger);
        Choices = new ReadOnlyObservableCollection<ChoiceDraftViewModel>(choices);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public event Action<EntryId>? TargetOpenRequested;

    public string Act
    {
        get => act;
        set
        {
            var locationChanged = SetEditableProperty(ref act, value ?? string.Empty);
            if (ShouldResetDescendants(locationChanged))
            {
                Chapter = string.Empty;
                Scene = string.Empty;
                NotifyLocationOptions();
            }
        }
    }

    public string Chapter
    {
        get => chapter;
        set
        {
            var locationChanged = SetEditableProperty(ref chapter, value ?? string.Empty);
            if (ShouldResetDescendants(locationChanged))
            {
                Scene = string.Empty;
                NotifyLocationOptions();
            }
        }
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

    public ImmutableArray<EditorFieldError> FieldErrors => fieldErrors;

    public string ActError => ErrorFor(nameof(Act));

    public string ChapterError => ErrorFor(nameof(Chapter));

    public string SceneError => ErrorFor(nameof(Scene));

    public string CodeError => ErrorFor(nameof(Code));

    public string IdentityDisplay => string.Join(" / ", new[] { Act, Chapter, Scene, Code }.Where(value => !string.IsNullOrWhiteSpace(value)));

    public ImmutableArray<string> AvailableActs => [.. knownLocations.Select(id => id.Act.Value).Distinct().Order(StringComparer.Ordinal)];

    public ImmutableArray<string> AvailableChapters => [.. knownLocations.Where(id => id.Act.Value == Act).Select(id => id.Chapter.Value).Distinct().Order(StringComparer.Ordinal)];

    public ImmutableArray<string> AvailableScenes => [.. knownLocations.Where(IsInActiveChapter).Select(id => id.Scene.Value).Distinct().Order(StringComparer.Ordinal)];

    public bool IsEditingEnabled => Volatile.Read(ref editingLockCount) == 0;

    internal EditorAuthoringService AuthoringService => authoringService;

    public void SetKnownLocations(IEnumerable<EntryId> locations)
    {
        knownLocations = [.. locations];
        NotifyLocationOptions();
    }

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
            onFailure: error => throw DescribeExpectedFailure(new InvalidOperationException(FormatError(error)), error));
    }

    public void ApplyCharacterRename(CharacterReferenceRename rename)
    {
        var wasDirty = IsDirty;
        savedDraft = savedDraft with { Prose = rename.Apply(savedDraft.Prose).Text };
        SetProperty(ref prose, rename.Apply(Prose).Text, nameof(Prose));
        RevalidateFields();
        NotifyDirtyStateChange(wasDirty);
    }

    public void NewEntry() => NewEntry(EntryCreationContext.Empty);

    public void NewEntry(EntryCreationContext context)
    {
        Interlocked.Increment(ref loadVersion);
        var wasDirty = IsDirty;
        suppressUnsavedChangeTracking = true;
        try
        {
            CurrentEntryId = null;
            IsExistingEntry = false;
            IsPlaceholder = false;
            SetProperty(ref act, context.Act.Match(id => id.Value, () => string.Empty), nameof(Act));
            SetProperty(ref chapter, context.Chapter.Match(id => id.Value, () => string.Empty), nameof(Chapter));
            SetProperty(ref scene, context.Scene.Match(id => id.Value, () => string.Empty), nameof(Scene));
            SetProperty(ref code, string.Empty, nameof(Code));
            SetProperty(ref prose, string.Empty, nameof(Prose));
            ErrorMessage = string.Empty;
            SetFieldErrors([]);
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
                LogEntrySaved(entry);
                if (IsCurrentEntryLoad(loadVersion))
                {
                    LoadExistingEntry(entry);
                }

                return true;
            },
            onFailure: error =>
            {
                LogEntryRejected(error);
                if (IsCurrentEntryLoad(loadVersion))
                {
                    ErrorMessage = FormatError(error);
                    SetFieldErrors(EditorFieldError.From(error));
                }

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
                LogEntryDeleted(id);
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
            onFailure: error => throw DescribeExpectedFailure(new InvalidOperationException(FormatError(error)), error));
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
            ]) { Palette = palette };
    }

    public ChoiceDraftViewModel AddChoice()
    {
        var wasDirty = IsDirty;
        var choice = new ChoiceDraftViewModel();
        AddChoice(choice);
        NotifyDirtyStateChange(wasDirty);
        RevalidateFields();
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
        RevalidateFields();
        RefreshChoicePresentation();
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
        var result = await gamebookStore.LoadEntries(ct);
        return result.Match(
            onSuccess: entries =>
            {
                var picker = new TargetPickerViewModel(entries.Select(entry => entry.Id), searchItems: entries.Select(EntrySearchItem.From));
                picker.PrefillLocation(EntryCreationContext.FromDraft(Act, Chapter, Scene));
                return picker;
            },
            onFailure: error => throw DescribeExpectedFailure(new InvalidOperationException(FormatError(error)), error));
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
            SetFieldErrors([]);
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
            RevalidateFields();
            OnPropertyChanged(nameof(IdentityDisplay));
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
        RefreshChoicePresentation();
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
        RevalidateFields();
        RefreshChoicePresentation();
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
        RevalidateFields();
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

    private string ErrorFor(string key) => string.Join(Environment.NewLine, fieldErrors.Where(error => error.FieldKey == key).Select(error => error.Message));

    private bool ShouldResetDescendants(bool locationChanged) => locationChanged && !IsExistingEntry;

    private bool IsCurrentEntryLoad(long version) => version == Volatile.Read(ref loadVersion);

    private bool IsInActiveChapter(EntryId id) => id.Act.Value == Act && id.Chapter.Value == Chapter;

    private void SetFieldErrors(ImmutableArray<EditorFieldError> errors)
    {
        fieldErrors = errors;
        OnPropertyChanged(nameof(FieldErrors));
        OnPropertyChanged(nameof(ActError));
        OnPropertyChanged(nameof(ChapterError));
        OnPropertyChanged(nameof(SceneError));
        OnPropertyChanged(nameof(CodeError));
        RefreshChoicePresentation();
    }

    private void RevalidateFields()
    {
        if (!fieldErrors.IsEmpty)
        {
            var snapshot = CaptureDraft();
            var result = EntryValidation.ValidateAndBuild(new SaveEntryCommand(snapshot.Act, snapshot.Chapter, snapshot.Scene, snapshot.Code, snapshot.Prose, snapshot.Choices));
            SetFieldErrors(result.Match(_ => ImmutableArray<EditorFieldError>.Empty, EditorFieldError.From));
        }
    }

    private void RefreshChoicePresentation()
    {
        for (var index = 0; index < choices.Count; index++)
        {
            var choiceIndex = index;
            var movement = (index > 0 ? ChoiceMovement.Up : ChoiceMovement.None)
                | (index < choices.Count - 1 ? ChoiceMovement.Down : ChoiceMovement.None);
            choices[index].SetPresentation(movement, [.. fieldErrors.Where(error => error.ChoiceIndex.Match(value => value == choiceIndex, () => false))]);
        }
    }

    private void NotifyLocationOptions()
    {
        OnPropertyChanged(nameof(AvailableActs));
        OnPropertyChanged(nameof(AvailableChapters));
        OnPropertyChanged(nameof(AvailableScenes));
        OnPropertyChanged(nameof(IdentityDisplay));
    }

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
