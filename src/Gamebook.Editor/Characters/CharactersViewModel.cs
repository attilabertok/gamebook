using System.Collections.Immutable;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using Avalonia.Controls;
using Gamebook.Application.Authoring;
using Gamebook.Application.Authoring.Characters;
using Gamebook.Application.Authoring.Errors;
using Gamebook.Domain.Characters;
using Gamebook.Domain.Foundation;
using Gamebook.Editor.Dialogs;
using Gamebook.Editor.Drafts;
using Microsoft.Extensions.Logging;

namespace Gamebook.Editor.Characters;

public sealed partial class CharactersViewModel : INotifyPropertyChanged
{
    private readonly EditorAuthoringService authoringService;
    private readonly IDialogService dialogService;
    private readonly ObservableCollection<CharacterItemViewModel> items = [];
    private string errorMessage = string.Empty;
    private string newName = string.Empty;
    private bool isBusy;
    private CharacterItemViewModel? selected;
    private CharacterReferenceIndex referenceIndex = CharacterReferenceIndex.Empty;
    private long referenceVersion;
    private long loadedReferenceVersion = -1;
    private string searchText = string.Empty;
    private CharacterReferenceFilter selectedReferenceFilter;
    private ReferenceLoadState referenceLoadState;

    public CharactersViewModel(EditorAuthoringService authoringService, IDialogService dialogService, ILogger<CharactersViewModel>? logger = null)
    {
        this.authoringService = authoringService ?? throw new ArgumentNullException(nameof(authoringService));
        this.dialogService = dialogService ?? throw new ArgumentNullException(nameof(dialogService));
        this.logger = ResolveLogger(logger);
        Items = new ReadOnlyObservableCollection<CharacterItemViewModel>(items);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public event Action? ContentChanged;

    public event Action<CharacterReferenceRename>? CharacterRenamed;

    public ReadOnlyObservableCollection<CharacterItemViewModel> Items { get; }

    public CharacterItemViewModel? Selected
    {
        get => selected;
        set
        {
            if (SetProperty(ref selected, value))
            {
                if (value is not null)
                {
                    history = history.Record(value.Name);
                }

                NotifyHistory();
                NotifyReferences();
                OnPropertyChanged(nameof(HasSelectedCharacter));
            }
        }
    }

    public string ErrorMessage
    {
        get => errorMessage;
        private set => SetProperty(ref errorMessage, value);
    }

    public string NewName
    {
        get => newName;
        set => SetProperty(ref newName, value ?? string.Empty);
    }

    public bool IsBusy
    {
        get => isBusy;
        private set
        {
            if (SetProperty(ref isBusy, value))
            {
                NotifyHistory();
            }
        }
    }

    public string SearchText
    {
        get => searchText;
        set
        {
            if (SetProperty(ref searchText, value ?? string.Empty))
            {
                OnPropertyChanged(nameof(FilteredItems));
            }
        }
    }

    public IEnumerable<CharacterItemViewModel> FilteredItems => Items.Where(item => item.Name.Value.Contains(SearchText, StringComparison.OrdinalIgnoreCase));

    public bool IsReferenceIndexStale => referenceVersion != loadedReferenceVersion;

    public bool HasSelectedCharacter => Selected is not null;

    public bool HasPendingColour => Selected?.HasPendingColour == true;

    public CharacterReferenceFilter[] ReferenceFilters { get; } = Enum.GetValues<CharacterReferenceFilter>();

    public CharacterReferenceFilter SelectedReferenceFilter
    {
        get => selectedReferenceFilter;
        set
        {
            if (SetProperty(ref selectedReferenceFilter, value))
            {
                NotifyReferences();
            }
        }
    }

    public string ReferenceStatus => referenceLoadState switch
    {
        ReferenceLoadState.Loading => "Loading references…",
        ReferenceLoadState.Failed => "Could not load references. Use Refresh to retry.",
        ReferenceLoadState.Ready when IsReferenceIndexStale => "Results need refreshing",
        ReferenceLoadState.Ready => "Saved content",
        _ => "References not loaded",
    };

    public ImmutableArray<CharacterSceneReferences> ReferenceScenes => Selected is { } item
        ? CharacterReferencesViewModel.Group(referenceIndex.ForName(item.Name.Value).Where(MatchesReferenceFilter))
        : [];

    public string ReferenceSummary => CharacterReferencesViewModel.Summarize(ReferenceScenes);

    public bool HasNoReferences => referenceLoadState == ReferenceLoadState.Ready && ReferenceScenes.IsEmpty;

    public void InvalidateReferences()
    {
        Interlocked.Increment(ref referenceVersion);
        OnPropertyChanged(nameof(IsReferenceIndexStale));
        OnPropertyChanged(nameof(ReferenceStatus));
    }

    public Task<bool> RefreshReferencesAsync(CancellationToken cancellationToken = default) => RunExclusiveAsync(() => LoadReferencesAsync(cancellationToken));

    public Task<bool> EnsurePendingColourAsync(Window? owner, CancellationToken cancellationToken = default) =>
        ResolvePendingColourAsync(owner, DiscardColour, cancellationToken);

    public async Task<bool> TrySelectByNameAsync(string name, Window? owner, CancellationToken cancellationToken = default)
    {
        var item = Items.FirstOrDefault(character => string.Equals(character.Name.Value, name, StringComparison.OrdinalIgnoreCase));
        if (item is null)
        {
            await dialogService.ShowErrorAsync($"Character '{name}' is not in the character catalogue.", cancellationToken);
            return false;
        }

        if (!await TrySelectAsync(item, owner, cancellationToken))
        {
            return false;
        }

        SearchText = string.Empty;
        return true;
    }

    public Task<bool> TrySelectAsync(CharacterItemViewModel item, Window? owner, CancellationToken cancellationToken = default) =>
        ChangeSelectionAsync(item, history.Record(item.Name), owner, cancellationToken);

    public Task<bool> RefreshAsync(CancellationToken cancellationToken = default) =>
        RunExclusiveAsync(async () =>
        {
            return await ReloadAsync(selected?.Name, cancellationToken);
        });

    public Task<bool> AddAsync(string? name, CancellationToken cancellationToken = default) =>
        RunExclusiveAsync(async () =>
        {
            var result = await authoringService.AddCharacterAsync(name, NameColor.Default, cancellationToken);
            if (!Succeeded(result))
            {
                return false;
            }

            NewName = string.Empty;
            ContentChanged?.Invoke();
            return await ReloadAsync(CharacterName.Create(name).Match(static value => value, static _ => null!), cancellationToken);
        });

    public async Task<bool> AddWithDraftProtectionAsync(string? name, Window? owner, CancellationToken cancellationToken = default) =>
        await EnsurePendingColourAsync(owner, cancellationToken) && await AddAsync(name, cancellationToken);

    public async Task<bool> RenameWithDraftProtectionAsync(CharacterItemViewModel item, Window? owner, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(item);
        var name = item.EditName;
        return await EnsurePendingColourAsync(owner, cancellationToken) && await RenameAsync(item, name, cancellationToken);
    }

    public Task<bool> RenameAsync(CharacterItemViewModel item, string? newName, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(item);
        return RunExclusiveAsync(() => CharacterName.Create(newName).Match(
            target => RenameValidatedAsync(item, target, cancellationToken),
            error => ReportFailureAsync(error.Message)));
    }

    public Task<bool> DeleteAsync(CharacterItemViewModel item, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(item);
        return RunExclusiveAsync(async () =>
        {
            var usage = await authoringService.LoadCharacterUsageAsync(item.Name, cancellationToken);
            return await usage.Match(
                async counts =>
                {
                    if (!await dialogService.ConfirmDeleteCharacterAsync(item.Name, counts, cancellationToken))
                    {
                        return false;
                    }

                    var result = await authoringService.DeleteCharacterAsync(item.Name, cancellationToken);
                    if (!Succeeded(result))
                    {
                        return false;
                    }

                    ContentChanged?.Invoke();
                    return await ReloadAsync(Selected?.Name, cancellationToken);
                },
                error => ReportFailureAsync(error));
        });
    }

    public Task<bool> ApplyColorAsync(CharacterItemViewModel item, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(item);

        return RunExclusiveAsync(async () =>
        {
            if (!item.CanApplyColour)
            {
                return false;
            }

            var color = item.Color;
            var result = await authoringService.SetCharacterColorAsync(item.Name, color, cancellationToken);
            if (!Succeeded(result))
            {
                return false;
            }

            item.MarkPersisted(color);
            return true;
        });
    }

    internal Task<bool> ConfirmPendingColourForDatabaseReplacementAsync(Window? owner, CancellationToken cancellationToken = default) =>
        ResolvePendingColourAsync(owner, static _ => true, cancellationToken);

    private static string FormatError(EditorErrorBase error) =>
        error switch
        {
            EditorDatabaseFailure failure => failure.Message,
            InvalidCharacter invalid => invalid.Message,
            CharacterAlreadyExists existing => $"Character '{existing.Name.Value}' already exists.",
            CharacterDoesNotExist missing => $"Character '{missing.Name.Value}' does not exist.",
            _ => error.ToString() ?? "Unknown editor error.",
        };

    private static bool DiscardColour(CharacterItemViewModel item)
    {
        item.Revert();
        return true;
    }

    private async Task<bool> ResolvePendingColourAsync(
        Window? owner,
        Func<CharacterItemViewModel, bool> onDiscard,
        CancellationToken cancellationToken = default)
    {
        if (Selected is not { HasPendingColour: true } item)
        {
            return true;
        }

        var decision = await dialogService.ConfirmPendingColourAsync(owner, item.Name, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        return decision switch
        {
            UnsavedChangesDecision.Save => await ApplyColorAsync(item, cancellationToken),
            UnsavedChangesDecision.Discard => onDiscard(item),
            _ => false,
        };
    }

    private async Task<bool> RenameValidatedAsync(CharacterItemViewModel item, CharacterName target, CancellationToken cancellationToken = default)
    {
        if (string.Equals(target.Value, item.Name.Value, StringComparison.Ordinal))
        {
            return false;
        }

        var usage = await authoringService.LoadCharacterUsageAsync(item.Name, cancellationToken);
        return await usage.Match(
            async counts =>
            {
                var rename = new CharacterReferenceRename(item.Name, target);
                if (!await dialogService.ConfirmRenameCharacterAsync(rename, counts, cancellationToken))
                {
                    return false;
                }

                var result = await authoringService.RenameCharacterAsync(item.Name, target.Value, cancellationToken);
                if (!Succeeded(result))
                {
                    return false;
                }

                history = history with { Entries = [.. history.Entries.Select(name => name.Equals(item.Name) ? target : name)] };
                CharacterRenamed?.Invoke(rename);
                ContentChanged?.Invoke();
                return await ReloadAsync(target, cancellationToken);
            },
            error => ReportFailureAsync(error));
    }

    private Task<bool> ReportFailureAsync(string message)
    {
        ErrorMessage = message;
        return Task.FromResult(false);
    }

    private async Task<bool> RunExclusiveAsync(Func<Task<bool>> operation)
    {
        if (IsBusy)
        {
            return false;
        }

        IsBusy = true;
        ErrorMessage = string.Empty;
        try
        {
            return await operation();
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            LogCharacterOperationFailed(exception);
            ErrorMessage = exception.GetBaseException().Message;
            return false;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task<int?> CountLinesAsync(CharacterName name, CancellationToken cancellationToken = default)
    {
        var result = await authoringService.CountCharacterLinesAsync(name, cancellationToken);
        return result.Match(
            onSuccess: static count => (int?)count,
            onFailure: error =>
            {
                LogCharacterRejection(error);
                ErrorMessage = FormatError(error);
                return null;
            });
    }

    private async Task<bool> ReloadAsync(CharacterName? select, CancellationToken cancellationToken = default)
    {
        var result = await authoringService.LoadCharactersAsync(cancellationToken);
        var characters = result.Match(
            onSuccess: static value => (ImmutableArray<Character>?)value,
            onFailure: error =>
            {
                ErrorMessage = FormatError(error);
                return null;
            });
        if (characters is not { } loaded)
        {
            return false;
        }

        items.Clear();
        foreach (var character in loaded)
        {
            items.Add(new CharacterItemViewModel(character));
        }

        var names = loaded.Select(character => character.Name).ToHashSet();
        history = history.Retain(names.Contains);
        var fallback = history.Entries.IsEmpty ? null : history.Entries[history.Position];
        var selectedName = select is null || names.Contains(select) ? select : fallback;
        Selected = items.FirstOrDefault(item => item.Name.Equals(selectedName));
        NotifyHistory();
        OnPropertyChanged(nameof(FilteredItems));
        await LoadReferencesAsync(cancellationToken);
        return true;
    }

    private async Task<bool> LoadReferencesAsync(CancellationToken cancellationToken = default)
    {
        referenceLoadState = ReferenceLoadState.Loading;
        NotifyReferences();
        try
        {
            var version = Volatile.Read(ref referenceVersion);
            var result = await authoringService.LoadCharacterReferencesAsync(cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            return result.Match(
                index =>
                {
                    if (version != Volatile.Read(ref referenceVersion))
                    {
                        referenceLoadState = ReferenceLoadState.NotLoaded;
                        NotifyReferences();
                        return false;
                    }

                    referenceIndex = index;
                    loadedReferenceVersion = version;
                    referenceLoadState = ReferenceLoadState.Ready;
                    NotifyReferences();
                    return true;
                },
                error =>
                {
                    ErrorMessage = FormatError(error);
                    referenceLoadState = ReferenceLoadState.Failed;
                    NotifyReferences();
                    return false;
                });
        }
        finally
        {
            if (referenceLoadState == ReferenceLoadState.Loading)
            {
                referenceLoadState = ReferenceLoadState.NotLoaded;
                NotifyReferences();
            }
        }
    }

    private void NotifyReferences()
    {
        OnPropertyChanged(nameof(ReferenceScenes));
        OnPropertyChanged(nameof(ReferenceSummary));
        OnPropertyChanged(nameof(HasNoReferences));
        OnPropertyChanged(nameof(IsReferenceIndexStale));
        OnPropertyChanged(nameof(ReferenceStatus));
    }

    private bool MatchesReferenceFilter(CharacterReference reference) => SelectedReferenceFilter switch
    {
        CharacterReferenceFilter.Speaking => reference.Kind == CharacterReferenceKind.Speaker,
        CharacterReferenceFilter.Mentioned => reference.Kind == CharacterReferenceKind.Mention,
        _ => true,
    };

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

    private bool Succeeded<T>(Result<T, EditorErrorBase> result) =>
        result.Match(
            onSuccess: static _ => true,
            onFailure: error =>
            {
                LogCharacterRejection(error);
                ErrorMessage = FormatError(error);
                return false;
            });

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
