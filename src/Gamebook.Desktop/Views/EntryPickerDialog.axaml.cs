using Avalonia.Input;
using Avalonia.Interactivity;
using Gamebook.Desktop.ViewModels;
using Gamebook.Domain.Ids;

namespace Gamebook.Desktop.Views;

public partial class EntryPickerDialog : Window
{
    public EntryPickerDialog()
    {
        InitializeComponent();
        Opened += FocusSearch;
        SearchBox.AddHandler(KeyDownEvent, OnSearchKeyDown, RoutingStrategies.Tunnel);
    }

    private void StartButton_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is EntryPickerViewModel { CanConfirm: true, SelectedEntryId: EntryId entryId })
        {
            Close(entryId);
        }
    }

    private void CancelButton_Click(object? sender, RoutedEventArgs e) => Close(null);

    private void FocusSearch(object? sender, EventArgs args) => SearchBox.Focus();

    private void OnSearchKeyDown(object? sender, KeyEventArgs args)
    {
        if (!CanMoveIntoResults(args))
        {
            return;
        }

        if (EntryOptionsList.SelectedIndex < 0)
        {
            EntryOptionsList.SelectedIndex = 0;
        }

        EntryOptionsList.Focus();
        args.Handled = true;
    }

    private bool CanMoveIntoResults(KeyEventArgs args) =>
        args.Key == Key.Down && args.KeyModifiers == KeyModifiers.None
        && DataContext is EntryPickerViewModel { HasNoMatches: false };
}
