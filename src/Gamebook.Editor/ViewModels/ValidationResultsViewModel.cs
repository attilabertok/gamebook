using System.Collections.Immutable;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using Gamebook.Application.Authoring;
using Gamebook.Domain;

namespace Gamebook.Editor.ViewModels;

public sealed class ValidationResultsViewModel : INotifyPropertyChanged
{
    public ValidationResultsViewModel(ImmutableArray<ValidationIssue> issues)
    {
        if (issues.IsDefault)
        {
            throw new ArgumentException("Validation issues must not be default.", nameof(issues));
        }

        if (issues.Any(static issue => issue is null))
        {
            throw new ArgumentException("Validation issues must not contain null items.", nameof(issues));
        }

        Results =
        [
            .. issues
                .Select(static issue => new ValidationResultViewModel(issue))
        ];
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public ImmutableArray<ValidationResultViewModel> Results { get; }

    public ValidationResultViewModel? SelectedResult
    {
        get;
        set
        {
            if (ReferenceEquals(field, value))
            {
                return;
            }

            field = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(SelectedEntryId));
            OnPropertyChanged(nameof(CanOpenSelectedEntry));
        }
    }

    public EntryId? SelectedEntryId => SelectedResult?.EntryId;

    public bool CanOpenSelectedEntry => SelectedResult?.CanOpenEntry == true;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}

public sealed record ValidationResultViewModel(ValidationIssue Issue)
{
    public ValidationSeverity Severity => Issue.Severity;

    public string Code => Issue.Code;

    public string Message => Issue.Message;

    public EntryId? EntryId => Issue.EntryId;

    public bool CanOpenEntry => EntryId is EntryId;

    public string EntryDisplayText => EntryId is { } entryId
        ? TargetPickerViewModel.FormatEntryId(entryId)
        : "—";
}
