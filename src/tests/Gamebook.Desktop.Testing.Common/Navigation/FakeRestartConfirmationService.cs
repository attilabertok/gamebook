using Gamebook.Desktop.Navigation;
using Gamebook.UI.Dialogs;

namespace Gamebook.Desktop.Testing.Common.Navigation;

internal sealed class FakeRestartConfirmationService(ConfirmationResult decision, List<string> events) : IRestartConfirmationService
{
    public Task<bool> ConfirmRestartAsync(Avalonia.Controls.Window? owner, string message, CancellationToken cancellationToken = default)
    {
        events.Add("confirm");
        return Task.FromResult(decision == ConfirmationResult.Confirmed);
    }
}
