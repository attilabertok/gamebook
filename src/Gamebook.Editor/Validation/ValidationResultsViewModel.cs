using System.Collections.Immutable;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using Gamebook.Application.Authoring.BookValidation;
using Gamebook.Domain.Entries;
using Humanizer;

namespace Gamebook.Editor.Validation;

public sealed class ValidationResultsViewModel : INotifyPropertyChanged
{
    private string selectedSeverity = "All";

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

    public ImmutableArray<string> SeverityFilters { get; } = ["All", "Error", "Warning", "Info"];

    public string SelectedSeverity
    {
        get => selectedSeverity;
        set
        {
            selectedSeverity = value;
            SelectedResult = null;
            OnPropertyChanged();
            OnPropertyChanged(nameof(FilteredResults));
        }
    }

    public ImmutableArray<ValidationResultViewModel> FilteredResults => [.. Results.Where(MatchesSeverity)];

    public string BookDisplayName { get; init; } = string.Empty;

    public string ScopeDescription { get; init; } = "Saved content";

    public string Summary => Results.IsEmpty
        ? "No issues found"
        : string.Join(" · ", Results.GroupBy(result => result.Severity).Select(group =>
            group.Key is ValidationSeverity.Error or ValidationSeverity.Warning
                ? group.Key.ToString().ToQuantity(group.Count())
                : $"{group.Count()} {group.Key}"));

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

    public ValidationResultsViewModel WithContext(string bookDisplayName, ValidationContentScope scope) =>
        new([.. Results.Select(result => result.Issue)])
        {
            BookDisplayName = bookDisplayName,
            ScopeDescription = scope == ValidationContentScope.SavedContentExcludingDraft ? "Saved content — unsaved changes were not included" : "Saved content",
        };

    private bool MatchesSeverity(ValidationResultViewModel result) => SelectedSeverity == "All" || result.Severity.ToString() == SelectedSeverity;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
