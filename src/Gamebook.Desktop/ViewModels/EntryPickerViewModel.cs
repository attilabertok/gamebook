using System.Collections.Immutable;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using Gamebook.Domain;

namespace Gamebook.Desktop.ViewModels;

public sealed class EntryPickerViewModel : INotifyPropertyChanged
{
    private EntryPickerOption? _selectedOption;

    public EntryPickerViewModel(ImmutableArray<EntryPickerOption> entryOptions, EntryPickerOption? selectedOption)
    {
        if (entryOptions.IsDefault)
        {
            throw new ArgumentException("Entry options must not be default.", nameof(entryOptions));
        }

        EntryOptions = entryOptions;
        _selectedOption = selectedOption;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public ImmutableArray<EntryPickerOption> EntryOptions { get; }

    public EntryPickerOption? SelectedOption
    {
        get => _selectedOption;
        set
        {
            if (ReferenceEquals(_selectedOption, value))
            {
                return;
            }

            _selectedOption = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(SelectedEntryId));
            OnPropertyChanged(nameof(CanConfirm));
        }
    }

    public EntryId? SelectedEntryId => SelectedOption?.EntryId;

    public bool CanConfirm => SelectedEntryId is EntryId;

    internal static EntryPickerViewModel Create(ImmutableArray<EntryId> entryIds, Option<EntryId> persistedStart)
    {
        var options = entryIds
            .Select(entryId => new EntryPickerOption(entryId, FormatEntry(entryId)))
            .ToImmutableArray();

        var selectedOption = persistedStart.Match(
            onSome: entryId => options.FirstOrDefault(option => option.EntryId == entryId),
            onNone: () => options.FirstOrDefault());

        selectedOption ??= options.FirstOrDefault();

        return new EntryPickerViewModel(options, selectedOption);
    }

    private static string FormatEntry(EntryId entryId) =>
        $"{entryId.Act.Value} / {entryId.Chapter.Value} / {entryId.Scene.Value} / {entryId.Code.Value}";

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}

public sealed record EntryPickerOption(EntryId EntryId, string DisplayText);
