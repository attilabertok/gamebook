using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Gamebook.Editor.Dialogs;

namespace Gamebook.Editor.TargetSelection;

public partial class TargetPickerDialog : Window
{
    public TargetPickerDialog()
    {
        InitializeComponent();
    }

    internal Task<TargetPickerDialogResult?> ShowDialogAsync(Window owner, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(owner);
        cancellationToken.ThrowIfCancellationRequested();

        return ModalDialogOperation.AwaitResultAsync(
            ShowDialog<TargetPickerDialogResult?>(owner),
            () => Dispatcher.UIThread.Post(() => Close()),
            cancellationToken);
    }

    private void SelectButton_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is TargetPickerViewModel { SelectedEntryId: { } entryId })
        {
            Close(new TargetPickerDialogResult(entryId, TargetSelectionAction.SelectExisting));
        }
    }

    private void CreatePlaceholderButton_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is TargetPickerViewModel viewModel
            && viewModel.TryGetPlaceholderTarget(out var entryId))
        {
            Close(new TargetPickerDialogResult(entryId, TargetSelectionAction.CreatePlaceholder));
        }
    }

    private void CancelButton_Click(object? sender, RoutedEventArgs e) => Close();
}
