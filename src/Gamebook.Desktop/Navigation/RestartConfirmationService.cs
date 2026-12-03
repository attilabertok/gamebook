using Gamebook.UI.Dialogs;

namespace Gamebook.Desktop.Navigation;

internal sealed class RestartConfirmationService(IWindowFactory? factory = null, IDialogHost? host = null) : IRestartConfirmationService
{
    private readonly IWindowFactory factory = factory ?? new WindowFactory();
    private readonly IDialogHost host = host ?? new DialogHost();

    public async Task<bool> ConfirmRestartAsync(Window? owner, string message, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);
        cancellationToken.ThrowIfCancellationRequested();
        var dialog = factory.Create<ConfirmationDialog>();
        dialog.Configure(new ConfirmationRequest("Restart reader", message, "Restart", "Cancel", ConfirmationDefaultAction.Cancel));
        return await host.ShowConfirmationAsync(dialog, owner, cancellationToken) == ConfirmationResult.Confirmed;
    }
}
