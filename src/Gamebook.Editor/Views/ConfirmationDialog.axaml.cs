using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Gamebook.Editor;

namespace Gamebook.Editor.Views;

public partial class ConfirmationDialog : Window
{
    public ConfirmationDialog()
    {
        InitializeComponent();
        DataContext = this;
    }

    public ConfirmationDialog(string title, string message, string confirmationText)
        : this()
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        ArgumentException.ThrowIfNullOrWhiteSpace(confirmationText);

        Title = title;
        Message = message;
        ConfirmationText = confirmationText;
        DataContext = null;
        DataContext = this;
    }

    public string Message { get; private set; } = string.Empty;

    public string ConfirmationText { get; private set; } = string.Empty;

    internal Task<bool> ShowDialogAsync(Window owner, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ct.ThrowIfCancellationRequested();

        return ModalDialogOperation.AwaitResultAsync(
            ShowDialog<bool>(owner),
            () => Dispatcher.UIThread.Post(() => Close(false)),
            ct);
    }

    private void ConfirmButton_Click(object? sender, RoutedEventArgs e) => Close(true);

    private void CancelButton_Click(object? sender, RoutedEventArgs e) => Close(false);
}
