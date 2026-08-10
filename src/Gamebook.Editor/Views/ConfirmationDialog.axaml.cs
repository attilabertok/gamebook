using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;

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

    internal async Task<bool> ShowDialogAsync(Window owner, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ct.ThrowIfCancellationRequested();

        using var registration = ct.Register(() => Dispatcher.UIThread.Post(() => Close(false)));
        return await ShowDialog<bool>(owner).WaitAsync(ct);
    }

    private void ConfirmButton_Click(object? sender, RoutedEventArgs e) => Close(true);

    private void CancelButton_Click(object? sender, RoutedEventArgs e) => Close(false);
}
