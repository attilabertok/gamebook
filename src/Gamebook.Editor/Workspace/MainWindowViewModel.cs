using System.Collections.Immutable;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using Gamebook.Application.Authoring;
using Gamebook.Application.Authoring.BookValidation;
using Gamebook.Application.Authoring.Errors;
using Gamebook.Domain.Characters;
using Gamebook.Domain.Entries;
using Gamebook.Domain.Foundation;
using Gamebook.Editor.BookSelection;
using Gamebook.Editor.Characters;
using Gamebook.Editor.Drafts;
using Gamebook.Editor.Entries;
using Gamebook.Editor.Navigation;
using Gamebook.Editor.Navigation.EntryBrowser;
using Gamebook.Editor.Playtesting;
using Gamebook.Editor.TargetSelection;
using Gamebook.Editor.Validation;
using Gamebook.UI.Story;

namespace Gamebook.Editor.Workspace;

public sealed partial class MainWindowViewModel : INotifyPropertyChanged
{
    private readonly IGamebookStore gamebookStore;
    private readonly EditorAuthoringService authoringService;
    private readonly EditorSessionContext session;
    private long selectionVersion;
    private long completedSelectionVersion;
    private long refreshGeneration;
    private SaveFeedback saveFeedback;
    private ImmutableArray<EntrySearchItem> searchItems = [];
    private string searchText = string.Empty;
    private Option<EntryCreationContext> explicitCreationContext;
    private EntryFilterOption selectedEntryFilter = EntryFilterOption.All;
    private Option<ValidationReportSnapshot> validationReport;
    private long contentVersion;

    public MainWindowViewModel(
        IGamebookStore gamebookStore,
        EntryEditorViewModel entryEditor,
        CharactersViewModel characters,
        EditorSessionContext? session = null)
    {
        this.gamebookStore = gamebookStore ?? throw new ArgumentNullException(nameof(gamebookStore));
        EntryEditor = entryEditor ?? throw new ArgumentNullException(nameof(entryEditor));
        Characters = characters ?? throw new ArgumentNullException(nameof(characters));
        authoringService = EntryEditor.AuthoringService;
        this.session = session ?? new EditorSessionContext(Path.Combine(AppContext.BaseDirectory, "data", "gamebook.db"));
        EntryEditor.PropertyChanged += OnEntryEditorPropertyChanged;
        Characters.ContentChanged += InvalidateSavedContent;
        Characters.CharacterRenamed += ApplyCharacterRename;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public EntryEditorViewModel EntryEditor { get; }

    public CharactersViewModel Characters { get; }

    public EditorNavigationService? Navigation { get; private set; }

    public string DatabasePath => session.DatabasePath;

    public string BookDisplayName => session.BookDisplayName;

    public string WindowTitle => session.WindowTitle;

    public bool IsSaving => saveFeedback == SaveFeedback.Saving;

    public bool CanSave => EntryEditor.IsDirty && EntryEditor.IsEditingEnabled && !IsSaving;

    public DraftState CurrentDraftState => EntryEditor.CurrentDraftState;

    public string SaveStatusText => saveFeedback.Display(CurrentDraftState);

    public EntryCreationContext SelectedCreationContext => explicitCreationContext.Match(
        selected => selected,
        () => EntryEditor.DraftLocation);

    public string CreationDestination => string.IsNullOrWhiteSpace(SelectedCreationContext.DisplayText)
        ? "Select a location or create your first chapter"
        : $"New entries in: {SelectedCreationContext.DisplayText}";

    public string SearchText
    {
        get => searchText;
        set
        {
            if (SetProperty(ref searchText, value ?? string.Empty))
            {
                NotifySearchResults();
            }
        }
    }

    public ImmutableArray<EntryFilterOption> EntryFilters { get; } = [EntryFilterOption.All, new(EntryFilter.Placeholders, "Placeholders"), new(EntryFilter.ValidationIssues, "Validation issues")];

    public EntryFilterOption SelectedEntryFilter
    {
        get => selectedEntryFilter;
        set
        {
            if (SetProperty(ref selectedEntryFilter, value ?? EntryFilterOption.All))
            {
                NotifySearchResults();
            }
        }
    }

    public string ValidationStatus => validationReport.Match(
        report => report.ContentVersion == contentVersion ? "Validation matches saved content" : "Validation may be stale — validate again",
        () => "Run Validate book to populate the issue filter");

    public bool IsSearching => !string.IsNullOrWhiteSpace(SearchText) || SelectedEntryFilter.Kind != EntryFilter.All;

    public bool HasNoSearchResults => IsSearching && SearchResults.IsEmpty;

    public ImmutableArray<EntrySearchItem> SearchResults => [.. searchItems.Where(MatchesSearch)];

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

    public void AttachNavigation(EditorNavigationService navigation) => Navigation = navigation;

    public void SelectCreationContext(EntryCreationContext context)
    {
        explicitCreationContext = Option<EntryCreationContext>.Some(context);
        NotifyCreationDestination();
    }

    public async Task RefreshAsync(CancellationToken cancellationToken = default)
    {
        var refreshGeneration = Interlocked.Increment(ref this.refreshGeneration);
        var result = await gamebookStore.LoadEntries(cancellationToken);
        var entries = result.Match(
            onSuccess: static value => value,
            onFailure: error => throw DescribeExpectedFailure(new InvalidOperationException(FormatError(error)), error));

        var acts = EntryTreeProjection.Build(entries);

        if (!IsCurrentRefresh(refreshGeneration))
        {
            return;
        }

        Acts = acts;
        ApplySearchEntries(entries);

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
                await EntryEditor.LoadAsync(selectedId, cancellationToken);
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

    public async Task RefreshTreeAsync(CancellationToken cancellationToken = default)
    {
        var refreshGeneration = Interlocked.Increment(ref this.refreshGeneration);
        var result = await gamebookStore.LoadEntries(cancellationToken);
        var entries = result.Match(
            onSuccess: static value => value,
            onFailure: error => throw DescribeExpectedFailure(new InvalidOperationException(FormatError(error)), error));

        if (IsCurrentRefresh(refreshGeneration))
        {
            Acts = EntryTreeProjection.Build(entries);
            ApplySearchEntries(entries);
        }
    }

    public async Task<bool> SelectEntryAsync(EntryId id, CancellationToken cancellationToken = default)
    {
        var selectionVersion = Interlocked.Increment(ref this.selectionVersion);

        try
        {
            await EntryEditor.LoadAsync(id, cancellationToken);

            if (selectionVersion != Volatile.Read(ref this.selectionVersion))
            {
                return false;
            }

            SelectedEntryId = id;
            FollowDraftCreationLocation();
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

    public void NewEntry() => NewEntry(SelectedCreationContext);

    public void NewEntry(EntryCreationContext context)
    {
        var selectionVersion = Interlocked.Increment(ref this.selectionVersion);
        Volatile.Write(ref completedSelectionVersion, selectionVersion);
        SelectedEntryId = null;
        EntryEditor.NewEntry(context);
        FollowDraftCreationLocation();
    }

    public async Task<bool> SaveAsync(CancellationToken cancellationToken = default)
    {
        var selectionVersion = Volatile.Read(ref this.selectionVersion);
        SetSaveFeedback(SaveFeedback.Saving);
        try
        {
            if (!await EntryEditor.SaveAsync(cancellationToken))
            {
                return false;
            }

            if (selectionVersion == Volatile.Read(ref this.selectionVersion))
            {
                SelectedEntryId = EntryEditor.CurrentEntryId;
                NotifyCreationDestination();

                SetSaveFeedback(SaveFeedback.Saved);
            }

            await RefreshAsync(cancellationToken);
            return true;
        }
        finally
        {
            if (IsSaving)
            {
                SetSaveFeedback(SaveFeedback.Idle);
            }
        }
    }

    public async Task<Result<PlaytestViewModel, EditorErrorBase>> CreatePlaytestAsync(CancellationToken cancellationToken = default)
    {
        var entries = await gamebookStore.LoadEntries(cancellationToken);
        var characters = await authoringService.LoadCharactersAsync(cancellationToken);
        return entries.Bind(saved => characters.Map(cast => new PlaytestViewModel(saved, new CharacterPalette(cast), authoringService.MentionSyntax)));
    }

    public async Task<ValidationResultsViewModel?> ValidateGamebookAsync(
        Func<TargetPickerViewModel, CancellationToken, Task<EntryId?>> requestStartEntryAsync,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(requestStartEntryAsync);

        var initialResult = await authoringService.ValidateGamebookAsync(Option<EntryId>.None(), cancellationToken);
        var startSelectionRequired = initialResult.Match(
            onSuccess: static _ => false,
            onFailure: static error => error is StartEntrySelectionRequired);

        if (!startSelectionRequired)
        {
            return initialResult.Match(
                onSuccess: SaveValidationReport,
                onFailure: error => throw DescribeExpectedFailure(new InvalidOperationException(FormatError(error)), error));
        }

        var picker = await CreateValidationStartPickerAsync(cancellationToken);
        var selectedStartEntryId = await requestStartEntryAsync(picker, cancellationToken);
        if (selectedStartEntryId is not { } startEntryId)
        {
            return null;
        }

        var validationResult = await authoringService.ValidateGamebookAsync(
            Option<EntryId>.Some(startEntryId),
            cancellationToken);
        return validationResult.Match(
            onSuccess: SaveValidationReport,
            onFailure: error => throw DescribeExpectedFailure(new InvalidOperationException(FormatError(error)), error));
    }

    private static string FormatError(EditorErrorBase error) =>
        error is EditorDatabaseFailure failure
            ? failure.Message
            : error.ToString() ?? "Unknown editor error.";

    private async Task<TargetPickerViewModel> CreateValidationStartPickerAsync(CancellationToken cancellationToken = default)
    {
        var result = await gamebookStore.GetEntryIds(cancellationToken);
        return result.Match(
            onSuccess: static entryIds => new TargetPickerViewModel(
                entryIds,
                placeholderCreation: PlaceholderCreation.Disabled),
            onFailure: error => throw DescribeExpectedFailure(new InvalidOperationException(FormatError(error)), error));
    }

    private bool IsCurrentRefresh(long refreshGeneration) =>
        refreshGeneration == Volatile.Read(ref this.refreshGeneration);

    private void ApplySearchEntries(IEnumerable<Entry> entries)
    {
        searchItems = [.. entries.Select(EntrySearchItem.From)];
        EntryEditor.SetKnownLocations(searchItems.Select(item => item.Id));
        InvalidateSavedContent();
        NotifySearchResults();
    }

    private bool MatchesSearch(EntrySearchItem item) => item.Matches(SearchText) && MatchesEntryFilter(item);

    private bool MatchesEntryFilter(EntrySearchItem item) => SelectedEntryFilter.Kind switch
    {
        EntryFilter.Placeholders => item.IsPlaceholder,
        EntryFilter.ValidationIssues => validationReport.Match(report => report.Issues.Any(issue => issue.EntryId == item.Id), () => false),
        _ => true,
    };

    private ValidationResultsViewModel SaveValidationReport(ImmutableArray<ValidationIssue> issues)
    {
        validationReport = Option<ValidationReportSnapshot>.Some(new(issues, contentVersion));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ValidationStatus)));
        NotifySearchResults();
        return new ValidationResultsViewModel(issues);
    }

    private void InvalidateSavedContent()
    {
        contentVersion++;
        Characters.InvalidateReferences();
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ValidationStatus)));
    }

    private void ApplyCharacterRename(CharacterReferenceRename rename)
    {
        EntryEditor.ApplyCharacterRename(rename);
        searchItems = [.. searchItems.Select(item => item.RenameCharacter(rename))];
        NotifySearchResults();
    }

    private void NotifySearchResults()
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SearchResults)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSearching)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(HasNoSearchResults)));
    }

    private void SetSaveFeedback(SaveFeedback value)
    {
        saveFeedback = value;
        NotifySaveStatus();
    }

    private void OnEntryEditorPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(EntryEditor.Act) or nameof(EntryEditor.Chapter) or nameof(EntryEditor.Scene))
        {
            NotifyCreationDestination();
        }

        if (e.PropertyName is nameof(EntryEditor.IsDirty) or nameof(EntryEditor.IsEditingEnabled))
        {
            NotifySaveStatus();
        }
    }

    private void FollowDraftCreationLocation()
    {
        explicitCreationContext = Option<EntryCreationContext>.None();
        NotifyCreationDestination();
    }

    private void NotifyCreationDestination()
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SelectedCreationContext)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CreationDestination)));
    }

    private void NotifySaveStatus()
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSaving)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CanSave)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SaveStatusText)));
    }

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
