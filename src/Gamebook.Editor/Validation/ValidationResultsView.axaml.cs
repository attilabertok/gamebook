using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Gamebook.Domain.Entries;
using Gamebook.Editor.Dialogs;

namespace Gamebook.Editor.Validation;

public partial class ValidationResultsView : Window
{
    public ValidationResultsView()
    {
        InitializeComponent();
    }

    internal EntryId? OpenedEntryId { get; private set; }

    internal Task<EntryId?> ShowDialogAsync(Window owner, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(owner);
        cancellationToken.ThrowIfCancellationRequested();

        return ModalDialogOperation.AwaitResultAsync(
            ShowDialog<EntryId?>(owner),
            () => Dispatcher.UIThread.Post(Close),
            cancellationToken);
    }

    internal void OpenResult(ValidationResultViewModel? result)
    {
        if (result?.EntryId is not { } entryId)
        {
            return;
        }

        OpenedEntryId = entryId;
        Close(entryId);
    }

    private void OpenButton_Click(object? sender, RoutedEventArgs e) =>
        OpenResult((sender as Button)?.Tag as ValidationResultViewModel);

    private void OpenSelectedButton_Click(object? sender, RoutedEventArgs e) =>
        OpenResult((DataContext as ValidationResultsViewModel)?.SelectedResult);

    private void ResultsList_DoubleTapped(object? sender, RoutedEventArgs e) =>
        OpenResult((DataContext as ValidationResultsViewModel)?.SelectedResult);

    private void CloseButton_Click(object? sender, RoutedEventArgs e) => Close();
}
