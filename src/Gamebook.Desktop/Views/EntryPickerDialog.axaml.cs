using Avalonia.Interactivity;
using Gamebook.Desktop.ViewModels;

namespace Gamebook.Desktop.Views;

public partial class EntryPickerDialog : Window
{
    public EntryPickerDialog()
    {
        InitializeComponent();
    }

    private void StartButton_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is EntryPickerViewModel { SelectedEntryId: EntryId entryId })
        {
            Close(entryId);
        }
    }

    private void CancelButton_Click(object? sender, RoutedEventArgs e) => Close(null);
}
