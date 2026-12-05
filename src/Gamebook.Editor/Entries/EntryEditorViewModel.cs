using System.Collections.Immutable;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Text;
using Gamebook.Application.Authoring;
using Gamebook.Application.Authoring.Entries;
using Gamebook.Application.Authoring.Errors;
using Gamebook.Domain.Characters;
using Gamebook.Domain.Entries;
using Gamebook.Domain.Foundation;
using Gamebook.Editor.Drafts;
using Gamebook.Editor.Navigation.EntryBrowser;
using Gamebook.Editor.Preview;
using Gamebook.Editor.TargetSelection;
using Gamebook.UI.Story;

namespace Gamebook.Editor.Entries;

public sealed partial class EntryEditorViewModel : INotifyPropertyChanged
{
    private readonly EditorAuthoringService authoringService;
    private readonly IEntryWriter entryWriter;
    private readonly IGamebookStore gamebookStore;
    private readonly ObservableCollection<ChoiceDraftViewModel> choices = [];

    private string act = string.Empty;
    private string chapter = string.Empty;
    private string scene = string.Empty;
    private string code = string.Empty;
    private string prose = string.Empty;
    private ImmutableArray<string> savedParagraphTexts = [];
    private bool suppressUnsavedChangeTracking;
    private SaveEntryCommand savedDraft = new(new EntryDraftIdentity(string.Empty, string.Empty, string.Empty, string.Empty), string.Empty, []);
    private long loadVersion;
    private int editingLockCount;
    private ImmutableArray<EntryId> knownLocations = [];
    private ImmutableArray<EditorFieldError> fieldErrors = [];

    public EntryEditorViewModel(
        EditorAuthoringService authoringService,
        IGamebookStore gamebookStore,
        IEntryWriter? entryWriter = null)
    {
        this.authoringService = authoringService ?? throw new ArgumentNullException(nameof(authoringService));
        this.gamebookStore = gamebookStore ?? throw new ArgumentNullException(nameof(gamebookStore));
        this.entryWriter = entryWriter ?? authoringService;
        Choices = new ReadOnlyObservableCollection<ChoiceDraftViewModel>(choices);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public event Action<EntryId>? TargetOpenRequested;

    public string Act
    {
        get => act;
        set
        {
            if (SetEditableProperty(ref act, value ?? string.Empty) && !IsExistingEntry)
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
            if (SetEditableProperty(ref chapter, value ?? string.Empty) && !IsExistingEntry)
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

    internal EntryCreationContext DraftLocation => EntryCreationContext.FromDraft(Act, Chapter, Scene);

    internal DraftState CurrentDraftState => IsDirty ? DraftState.Unsaved : DraftState.Clean;

    internal EditorAuthoringService AuthoringService => authoringService;

    public void SetKnownLocations(IEnumerable<EntryId> locations)
    {
        knownLocations = [.. locations];
        NotifyLocationOptions();
    }

    public async Task LoadAsync(EntryId id, CancellationToken cancellationToken = default)
    {
        var loadVersion = Interlocked.Increment(ref this.loadVersion);
        var result = await gamebookStore.LoadEntry(id, cancellationToken);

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
        var previousState = CurrentDraftState;
        var currentProse = Prose;
        var proseWasEdited = !string.Equals(currentProse, savedDraft.Text, StringComparison.Ordinal);
        savedParagraphTexts = [.. savedParagraphTexts.Select(paragraph => rename.Apply(paragraph).Text)];
        var savedText = EntryDraftParser.FormatParagraphs([.. savedParagraphTexts.Select(paragraph => new Paragraph(paragraph))]);
        savedDraft = savedDraft with { Text = savedText };
        var rewrittenProse = proseWasEdited
            ? RenameDraftParagraphsPreservingLayout(currentProse, rename)
            : savedText;
        SetProperty(ref prose, rewrittenProse, nameof(Prose));
        RevalidateFields();
        NotifyDirtyStateChange(previousState);
    }

    public void NewEntry() => NewEntry(EntryCreationContext.Empty);

    public void NewEntry(EntryCreationContext context)
    {
        Interlocked.Increment(ref loadVersion);
        var previousState = CurrentDraftState;
        suppressUnsavedChangeTracking = true;
        try
        {
            CurrentEntryId = null;
            savedParagraphTexts = [];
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
            SetSavedDraft(CaptureDraft(), previousState);
        }
    }

    public async Task<bool> SaveAsync(CancellationToken cancellationToken = default)
    {
        var loadVersion = Volatile.Read(ref this.loadVersion);
        var result = await entryWriter.SaveEntryAsync(CaptureDraft(), cancellationToken);

        return result.Match(
            onSuccess: entry =>
            {
                if (IsCurrentEntryLoad(loadVersion))
                {
                    LoadExistingEntry(entry);
                }

                return true;
            },
            onFailure: error =>
            {
                if (IsCurrentEntryLoad(loadVersion))
                {
                    ErrorMessage = FormatError(error);
                    SetFieldErrors(EditorFieldError.From(error));
                }

                return false;
            });
    }

    public async Task<Result<Unit, EditorErrorBase>> DeleteAsync(CancellationToken cancellationToken = default)
    {
        if (CurrentEntryId is not EntryId id)
        {
            throw new InvalidOperationException("There is no saved entry to delete.");
        }

        var result = await entryWriter.DeleteEntryAsync(id, cancellationToken);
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

    public async Task<EntryPreview> CreatePreviewAsync(CancellationToken cancellationToken = default)
    {
        var result = await authoringService.LoadCharactersAsync(cancellationToken);
        var characters = result.Match(
            onSuccess: static value => value,
            onFailure: error => throw DescribeExpectedFailure(new InvalidOperationException(FormatError(error)), error));
        return CreatePreview(new CharacterPalette(characters));
    }

    public EntryPreview CreatePreview(CharacterPalette? palette = null)
    {
        palette ??= CharacterPalette.Empty;
        var paragraphs = string.Equals(Prose, savedDraft.Text, StringComparison.Ordinal)
            ? savedParagraphTexts
            : EntryDraftParser.ParseParagraphs(Prose).Select(paragraph => paragraph.Text).ToImmutableArray();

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
            ])
        {
            Palette = palette,
            Syntax = authoringService.MentionSyntax,
        };
    }

    public ChoiceDraftViewModel AddChoice()
    {
        var previousState = CurrentDraftState;
        var choice = new ChoiceDraftViewModel();
        AddChoice(choice);
        NotifyDirtyStateChange(previousState);
        RevalidateFields();
        return choice;
    }

    public bool RemoveChoice(ChoiceDraftViewModel choice)
    {
        ArgumentNullException.ThrowIfNull(choice);

        var previousState = CurrentDraftState;
        if (!choices.Remove(choice))
        {
            return false;
        }

        choice.PropertyChanged -= OnChoicePropertyChanged;
        RevalidateFields();
        RefreshChoicePresentation();
        NotifyDirtyStateChange(previousState);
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

    public async Task<TargetPickerViewModel> CreateTargetPickerAsync(CancellationToken cancellationToken = default)
    {
        var result = await gamebookStore.LoadEntries(cancellationToken);
        return result.Match(
            onSuccess: entries =>
            {
                var picker = new TargetPickerViewModel(entries.Select(entry => entry.Id), searchItems: entries.Select(EntrySearchItem.From));
                picker.PrefillLocation(DraftLocation);
                return picker;
            },
            onFailure: error => throw DescribeExpectedFailure(new InvalidOperationException(FormatError(error)), error));
    }

    public async Task<bool> CreateMissingTargetAsync(
        ChoiceDraftViewModel choice,
        EntryId target,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(choice);
        if (!choices.Contains(choice))
        {
            return false;
        }

        var result = await authoringService.CreatePlaceholderAsync(target, cancellationToken);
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

    private static string FormatError(EditorErrorBase error) =>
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

    private static bool DraftsMatch(SaveEntryCommand left, SaveEntryCommand right) =>
        left.Identity == right.Identity && left.Text == right.Text && left.Choices.SequenceEqual(right.Choices);

    private static string RenameDraftParagraphsPreservingLayout(string text, CharacterReferenceRename rename)
    {
        var rewritten = new StringBuilder(text.Length);
        var cursor = 0;
        var paragraphStart = -1;
        var paragraphEnd = -1;
        var lineStart = 0;

        while (lineStart < text.Length)
        {
            var lineEnd = lineStart;
            while (lineEnd < text.Length && text[lineEnd] is not '\r' and not '\n')
            {
                lineEnd++;
            }

            var nextLine = lineEnd;
            if (nextLine < text.Length)
            {
                nextLine += text[nextLine] == '\r' && nextLine + 1 < text.Length && text[nextLine + 1] == '\n' ? 2 : 1;
            }

            if (string.IsNullOrWhiteSpace(text[lineStart..lineEnd]))
            {
                AppendRewrittenParagraph();
                paragraphStart = -1;
            }
            else
            {
                paragraphStart = paragraphStart < 0 ? lineStart : paragraphStart;
                paragraphEnd = lineEnd;
            }

            lineStart = nextLine;
        }

        AppendRewrittenParagraph();
        rewritten.Append(text, cursor, text.Length - cursor);
        return rewritten.ToString();

        void AppendRewrittenParagraph()
        {
            if (paragraphStart < 0)
            {
                return;
            }

            rewritten.Append(text, cursor, paragraphStart - cursor);
            rewritten.Append(rename.Apply(text[paragraphStart..paragraphEnd]).Text);
            cursor = paragraphEnd;
        }
    }

    private void LoadExistingEntry(Entry entry)
    {
        var previousState = CurrentDraftState;
        suppressUnsavedChangeTracking = true;
        try
        {
            CurrentEntryId = entry.Id;
            savedParagraphTexts = [.. entry.Paragraphs.Select(paragraph => paragraph.Text)];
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
            SetSavedDraft(CaptureDraft(), previousState);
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

        var previousState = CurrentDraftState;
        field = value;
        OnPropertyChanged(propertyName);

        if (!suppressUnsavedChangeTracking
            && propertyName is nameof(Act)
                or nameof(Chapter)
                or nameof(Scene)
                or nameof(Code)
                or nameof(Prose))
        {
            NotifyDirtyStateChange(previousState);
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

        var previousState = CurrentDraftState;
        choices.Move(index, destination);
        RevalidateFields();
        RefreshChoicePresentation();
        NotifyDirtyStateChange(previousState);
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
            var result = EntryValidation.ValidateAndBuild(CaptureDraft());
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

    private SaveEntryCommand CaptureDraft()
    {
        var command = new SaveEntryCommand(
            new EntryDraftIdentity(Act, Chapter, Scene, Code),
            Prose,
            [
                .. choices
                    .Select(choice => new SaveChoiceCommand(choice.Text, choice.Target))
            ]);
        return string.Equals(Prose, savedDraft.Text, StringComparison.Ordinal)
            ? command with { Paragraphs = [.. savedParagraphTexts.Select(text => new Paragraph(text))] }
            : command;
    }

    private void SetSavedDraft(SaveEntryCommand savedDraft, DraftState previousState)
    {
        this.savedDraft = savedDraft;
        NotifyDirtyStateChange(previousState);
    }

    private void NotifyDirtyStateChange(DraftState previousState)
    {
        if (previousState == CurrentDraftState)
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
}
