using Gamebook.UI.Dialogs;

namespace Gamebook.Desktop;

internal sealed class RestartConfirmationService(IWindowFactory? factory = null, IDialogHost? host = null) : IRestartConfirmationService
{
    private readonly IWindowFactory factory = factory ?? new WindowFactory();
    private readonly IDialogHost host = host ?? new DialogHost();

    public async Task<bool> ConfirmRestartAsync(Window? owner, string message, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(message);
        ct.ThrowIfCancellationRequested();
        var dialog = factory.Create<ConfirmationDialog>();
        dialog.Configure(new ConfirmationRequest("Restart reader", message, "Restart", "Cancel", ConfirmationDefaultAction.Cancel));
        return await host.ShowConfirmationAsync(dialog, owner, ct) == ConfirmationResult.Confirmed;
    }
}
