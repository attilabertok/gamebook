using System.Collections.Immutable;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using Gamebook.Domain.Entries;
using Gamebook.Domain.Foundation;
using Gamebook.Editor.Entries;
using Gamebook.Editor.Navigation.EntryBrowser;

namespace Gamebook.Editor.TargetSelection;

public sealed class TargetPickerViewModel : INotifyPropertyChanged
{
    private readonly ImmutableArray<TargetPickerOption> allTargets;

    public TargetPickerViewModel(
        IEnumerable<EntryId> entryIds,
        PlaceholderCreation placeholderCreation = PlaceholderCreation.Allowed,
        IEnumerable<EntrySearchItem>? searchItems = null)
    {
        ArgumentNullException.ThrowIfNull(entryIds);

        var entries = (searchItems ?? []).ToDictionary(item => item.Id);
        allTargets =
        [
            .. entryIds
                .Distinct()
                .OrderBy(entryId => entryId.Format(), StringComparer.Ordinal)
                .Select(entryId => entries.TryGetValue(entryId, out var item)
                    ? new TargetPickerOption(entryId, entryId.FormatForDisplay(), item.Excerpt, item.SearchContent)
                    : new TargetPickerOption(entryId, entryId.FormatForDisplay()))
        ];
        FilteredTargets = allTargets;
        AllowPlaceholderCreation = placeholderCreation == PlaceholderCreation.Allowed;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public ImmutableArray<TargetPickerOption> FilteredTargets { get; private set; }

    public bool AllowPlaceholderCreation { get; }

    public bool NoMatchingTargets => FilteredTargets.IsEmpty;

    [SuppressMessage(WarningSuppression.Category, WarningSuppression.Rule.Sa1513, Justification = WarningSuppression.Reason)]
    [SuppressMessage(WarningSuppression.Category, WarningSuppression.Rule.Sa1500, Justification = WarningSuppression.Reason)]
    public string SearchText
    {
        get;
        set
        {
            value ??= string.Empty;
            if (!SetProperty(ref field, value))
            {
                return;
            }

            FilteredTargets =
            [
                .. allTargets
                    .Where(option => Matches(option, value))
            ];
            if (SelectedTarget is { } selected && !FilteredTargets.Contains(selected))
            {
                SelectedTarget = null;
            }

            OnPropertyChanged(nameof(FilteredTargets));
            OnPropertyChanged(nameof(NoMatchingTargets));
        }
    } = string.Empty;

    public TargetPickerOption? SelectedTarget
    {
        get;
        set
        {
            if (!SetProperty(ref field, value))
            {
                return;
            }

            OnPropertyChanged(nameof(SelectedEntryId));
            OnPropertyChanged(nameof(CanSelect));
        }
    }

    public EntryId? SelectedEntryId => SelectedTarget?.EntryId;

    public bool CanSelect => SelectedEntryId is not null;

    [SuppressMessage(WarningSuppression.Category, WarningSuppression.Rule.Sa1513, Justification = WarningSuppression.Reason)]
    [SuppressMessage(WarningSuppression.Category, WarningSuppression.Rule.Sa1500, Justification = WarningSuppression.Reason)]
    public string PlaceholderAct
    {
        get;
        set => SetPlaceholderProperty(ref field, value);
    } = string.Empty;

    [SuppressMessage(WarningSuppression.Category, WarningSuppression.Rule.Sa1513, Justification = WarningSuppression.Reason)]
    [SuppressMessage(WarningSuppression.Category, WarningSuppression.Rule.Sa1500, Justification = WarningSuppression.Reason)]
    public string PlaceholderChapter
    {
        get;
        set => SetPlaceholderProperty(ref field, value);
    } = string.Empty;

    [SuppressMessage(WarningSuppression.Category, WarningSuppression.Rule.Sa1513, Justification = WarningSuppression.Reason)]
    [SuppressMessage(WarningSuppression.Category, WarningSuppression.Rule.Sa1500, Justification = WarningSuppression.Reason)]
    public string PlaceholderScene
    {
        get;
        set => SetPlaceholderProperty(ref field, value);
    } = string.Empty;

    [SuppressMessage(WarningSuppression.Category, WarningSuppression.Rule.Sa1513, Justification = WarningSuppression.Reason)]
    [SuppressMessage(WarningSuppression.Category, WarningSuppression.Rule.Sa1500, Justification = WarningSuppression.Reason)]
    public string PlaceholderCode
    {
        get;
        set => SetPlaceholderProperty(ref field, value);
    } = string.Empty;

    public bool CanCreatePlaceholder =>
        !string.IsNullOrWhiteSpace(PlaceholderAct)
        && !string.IsNullOrWhiteSpace(PlaceholderChapter)
        && !string.IsNullOrWhiteSpace(PlaceholderScene)
        && !string.IsNullOrWhiteSpace(PlaceholderCode);

    public void PrefillLocation(EntryCreationContext context)
    {
        PlaceholderAct = context.Act.Match(id => id.Value, () => string.Empty);
        PlaceholderChapter = context.Chapter.Match(id => id.Value, () => string.Empty);
        PlaceholderScene = context.Scene.Match(id => id.Value, () => string.Empty);
        PlaceholderCode = string.Empty;
    }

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

    private static bool Matches(TargetPickerOption option, string searchText)
    {
        if (string.IsNullOrWhiteSpace(searchText))
        {
            return true;
        }

        var id = option.EntryId;
        return option.DisplayText.Contains(searchText, StringComparison.OrdinalIgnoreCase)
            || option.SearchContent.Contains(searchText, StringComparison.OrdinalIgnoreCase)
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
