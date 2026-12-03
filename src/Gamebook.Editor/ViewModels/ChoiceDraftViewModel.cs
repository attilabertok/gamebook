using System.Collections.Immutable;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using Gamebook.Domain.Entries;
using Gamebook.Domain.Foundation;

namespace Gamebook.Editor.ViewModels;

public sealed class ChoiceDraftViewModel : INotifyPropertyChanged
{
    private ImmutableArray<EditorFieldError> errors = [];
    private ChoiceMovement availableMovement;

    public event PropertyChangedEventHandler? PropertyChanged;

    [SuppressMessage(WarningSuppression.Category, WarningSuppression.Rule.Sa1513, Justification = WarningSuppression.Reason)]
    [SuppressMessage(WarningSuppression.Category, WarningSuppression.Rule.Sa1500, Justification = WarningSuppression.Reason)]
    public string Text
    {
        get;
        set => SetProperty(ref field, value ?? string.Empty);
    } = string.Empty;

    public EntryId? Target
    {
        get;
        set
        {
            if (!SetProperty(ref field, value))
            {
                return;
            }

            OnPropertyChanged(nameof(HasTarget));
            OnPropertyChanged(nameof(TargetDisplayText));
        }
    }

    public bool HasTarget => Target is not null;

    public bool CanMoveUp => availableMovement.HasFlag(ChoiceMovement.Up);

    public bool CanMoveDown => availableMovement.HasFlag(ChoiceMovement.Down);

    public string TextError => string.Join(Environment.NewLine, errors.Where(error => error.FieldKey == "Text").Select(error => error.Message));

    public string TargetError => string.Join(Environment.NewLine, errors.Where(error => error.FieldKey == "Target").Select(error => error.Message));

    public string TargetDisplayText => Target is { } target
        ? target.Format()
        : "Select target…";

    public void SetPresentation(ChoiceMovement movement, ImmutableArray<EditorFieldError> fieldErrors)
    {
        availableMovement = movement;
        errors = fieldErrors;
        OnPropertyChanged(nameof(CanMoveUp));
        OnPropertyChanged(nameof(CanMoveDown));
        OnPropertyChanged(nameof(TextError));
        OnPropertyChanged(nameof(TargetError));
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
