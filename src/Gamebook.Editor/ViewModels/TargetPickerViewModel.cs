using System.Collections.Immutable;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using Gamebook.Domain;

namespace Gamebook.Editor.ViewModels;

public sealed class TargetPickerViewModel : INotifyPropertyChanged
{
    private readonly ImmutableArray<TargetPickerOption> _allTargets;
    private string _searchText = string.Empty;
    private TargetPickerOption? _selectedTarget;
    private string _placeholderAct = string.Empty;
    private string _placeholderChapter = string.Empty;
    private string _placeholderScene = string.Empty;
    private string _placeholderCode = string.Empty;

    public TargetPickerViewModel(
        IEnumerable<EntryId> entryIds,
        bool allowPlaceholderCreation = true)
    {
        ArgumentNullException.ThrowIfNull(entryIds);

        _allTargets = entryIds
            .Distinct()
            .OrderBy(FormatEntryId, StringComparer.Ordinal)
            .Select(entryId => new TargetPickerOption(entryId, FormatEntryId(entryId)))
            .ToImmutableArray();
        FilteredTargets = _allTargets;
        AllowPlaceholderCreation = allowPlaceholderCreation;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public ImmutableArray<TargetPickerOption> FilteredTargets { get; private set; }

    public bool AllowPlaceholderCreation { get; }

    public string SearchText
    {
        get => _searchText;
        set
        {
            value ??= string.Empty;
            if (!SetProperty(ref _searchText, value))
            {
                return;
            }

            FilteredTargets = _allTargets
                .Where(option => Matches(option, value))
                .ToImmutableArray();
            OnPropertyChanged(nameof(FilteredTargets));
        }
    }

    public TargetPickerOption? SelectedTarget
    {
        get => _selectedTarget;
        set
        {
            if (!SetProperty(ref _selectedTarget, value))
            {
                return;
            }

            OnPropertyChanged(nameof(SelectedEntryId));
            OnPropertyChanged(nameof(CanSelect));
        }
    }

    public EntryId? SelectedEntryId => SelectedTarget?.EntryId;

    public bool CanSelect => SelectedEntryId is EntryId;

    public string PlaceholderAct
    {
        get => _placeholderAct;
        set => SetPlaceholderProperty(ref _placeholderAct, value);
    }

    public string PlaceholderChapter
    {
        get => _placeholderChapter;
        set => SetPlaceholderProperty(ref _placeholderChapter, value);
    }

    public string PlaceholderScene
    {
        get => _placeholderScene;
        set => SetPlaceholderProperty(ref _placeholderScene, value);
    }

    public string PlaceholderCode
    {
        get => _placeholderCode;
        set => SetPlaceholderProperty(ref _placeholderCode, value);
    }

    public bool CanCreatePlaceholder =>
        !string.IsNullOrWhiteSpace(PlaceholderAct)
        && !string.IsNullOrWhiteSpace(PlaceholderChapter)
        && !string.IsNullOrWhiteSpace(PlaceholderScene)
        && !string.IsNullOrWhiteSpace(PlaceholderCode);

    public bool TryGetPlaceholderTarget(out EntryId entryId)
    {
        if (!CanCreatePlaceholder)
        {
            entryId = default;
            return false;
        }

        entryId = new EntryId(
            new ActId(PlaceholderAct),
            new ChapterId(PlaceholderChapter),
            new SceneId(PlaceholderScene),
            new EntryCode(PlaceholderCode));
        return true;
    }

    public static string FormatEntryId(EntryId entryId) =>
        $"{entryId.Act.Value} / {entryId.Chapter.Value} / {entryId.Scene.Value} / {entryId.Code.Value}";

    private static bool Matches(TargetPickerOption option, string searchText)
    {
        if (string.IsNullOrWhiteSpace(searchText))
        {
            return true;
        }

        var id = option.EntryId;
        return option.DisplayText.Contains(searchText, StringComparison.OrdinalIgnoreCase)
            || id.Act.Value.Contains(searchText, StringComparison.OrdinalIgnoreCase)
            || id.Chapter.Value.Contains(searchText, StringComparison.OrdinalIgnoreCase)
            || id.Scene.Value.Contains(searchText, StringComparison.OrdinalIgnoreCase)
            || id.Code.Value.Contains(searchText, StringComparison.OrdinalIgnoreCase);
    }

    private void SetPlaceholderProperty(
        ref string field,
        string? value,
        [CallerMemberName] string? propertyName = null)
    {
        if (SetProperty(ref field, value ?? string.Empty, propertyName))
        {
            OnPropertyChanged(nameof(CanCreatePlaceholder));
        }
    }

    private bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}

public sealed record TargetPickerOption(EntryId EntryId, string DisplayText);
