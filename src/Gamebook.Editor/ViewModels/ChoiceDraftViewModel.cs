using System.ComponentModel;
using System.Runtime.CompilerServices;
using Gamebook.Domain;

namespace Gamebook.Editor.ViewModels;

public sealed class ChoiceDraftViewModel : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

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

    public bool HasTarget => Target is EntryId;

    public string TargetDisplayText => Target is EntryId target
        ? TargetPickerViewModel.FormatEntryId(target)
        : "Select target…";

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
