using Gamebook.Domain.Foundation;
using Gamebook.Domain.Ids;
using Gamebook.UI;
using Microsoft.Extensions.Logging;

namespace Gamebook.Desktop.ViewModels;

public sealed partial class EntryPickerViewModel : ViewModelBase<EntryPickerViewModel>
{
    private EntryPickerOption? selectedOption;
    private string searchText = string.Empty;

    private EntryPickerViewModel(
        ImmutableArray<EntryPickerOption> entryOptions,
        EntryPickerOption? selectedOption,
        ILogger<EntryPickerViewModel>? logger = null)
        : base(logger)
    {
        if (entryOptions.IsDefault)
        {
            throw new ArgumentException(ErrorMessage.EntryOptionsMustNotBeDefault, nameof(entryOptions));
        }

        EntryOptions = entryOptions;
        this.selectedOption = selectedOption;
    }

    public ImmutableArray<EntryPickerOption> EntryOptions { get; }

    public ImmutableArray<EntryPickerOption> FilteredOptions => EntryPickerSearch.Filter(EntryOptions, SearchText);

    public bool HasNoMatches => FilteredOptions.IsEmpty;

    public string EmptyMessage => EntryOptions.IsEmpty ? "This book has no entries." : "No entries match your search.";

    public string SearchText
    {
        get => searchText;
        set
        {
            var next = value ?? string.Empty;
            if (searchText == next)
            {
                return;
            }

            searchText = next;
            OnPropertyChanged();
            OnPropertyChanged(nameof(FilteredOptions));
            OnPropertyChanged(nameof(HasNoMatches));
            OnPropertyChanged(nameof(EmptyMessage));
            if (!IsVisible(selectedOption))
            {
                SelectedOption = null;
            }
        }
    }

    public EntryPickerOption? SelectedOption
    {
        get => selectedOption;
        set
        {
            var visibleOption = IsVisible(value) ? value : null;
            if (ReferenceEquals(selectedOption, visibleOption))
            {
                return;
            }

            LogValueChanged(nameof(SelectedOption), selectedOption?.EntryId, visibleOption?.EntryId, EntryIdFormatter.Format);
            selectedOption = visibleOption;
            OnPropertyChanged();
            OnPropertyChanged(nameof(SelectedEntryId));
            OnPropertyChanged(nameof(CanConfirm));
        }
    }

    public EntryId? SelectedEntryId => SelectedOption?.EntryId;

    public bool CanConfirm => IsVisible(SelectedOption);

    internal static EntryPickerViewModel Create(
        ImmutableArray<EntryId> entryIds,
        Option<EntryId> persistedStart,
        ILogger<EntryPickerViewModel> logger)
    {
        logger.LogDebug("Creating entry picker view model");

        var options = entryIds
            .Select(entryId => new EntryPickerOption(entryId, entryId.Format()))
            .ToImmutableArray();

        var selectedOption = persistedStart.Match(
            onSome: entryId => options.FirstOrDefault(option => option.EntryId == entryId),
            onNone: () => options.FirstOrDefault());

        selectedOption ??= options.FirstOrDefault();

        var result = new EntryPickerViewModel(options, selectedOption, logger);
        logger.LogDebug("Created entry picker view model");

        return result;
    }

    private bool IsVisible(EntryPickerOption? option) => option is not null && FilteredOptions.Contains(option);
}
