using Gamebook.UI.Dialogs;

namespace Gamebook.Desktop.Dialogs;

internal sealed class ErrorDialogService(IWindowFactory? factory = null, IDialogHost? host = null) : IErrorDialogService
{
    private readonly IWindowFactory factory = factory ?? new WindowFactory();
    private readonly IDialogHost host = host ?? new DialogHost();

    public Task ShowErrorAsync(string message, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);
        cancellationToken.ThrowIfCancellationRequested();
        var owner = (Avalonia.Application.Current?.ApplicationLifetime as Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime)?.MainWindow;
        var dialog = factory.Create<MessageDialog>();
        dialog.Configure(new MessageRequest("Reader error", message, "OK"));
        return host.ShowMessageAsync(dialog, owner, cancellationToken);
    }
}
