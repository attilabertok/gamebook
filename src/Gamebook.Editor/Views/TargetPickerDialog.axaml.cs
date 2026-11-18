using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Gamebook.Editor.ViewModels;

namespace Gamebook.Editor.Views;

public partial class TargetPickerDialog : Window
{
    public TargetPickerDialog()
    {
        InitializeComponent();
    }

    internal Task<TargetPickerDialogResult?> ShowDialogAsync(Window owner, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ct.ThrowIfCancellationRequested();

        return ModalDialogOperation.AwaitResultAsync(
            ShowDialog<TargetPickerDialogResult?>(owner),
            () => Dispatcher.UIThread.Post(() => Close()),
            ct);
    }

    private void SelectButton_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is TargetPickerViewModel { SelectedEntryId: { } entryId })
        {
            Close(new TargetPickerDialogResult(entryId, CreatePlaceholder: false));
        }
    }

    private void CreatePlaceholderButton_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is TargetPickerViewModel viewModel
            && viewModel.TryGetPlaceholderTarget(out var entryId))
        {
            Close(new TargetPickerDialogResult(entryId, CreatePlaceholder: true));
        }
    }

    private void CancelButton_Click(object? sender, RoutedEventArgs e) => Close();
}
