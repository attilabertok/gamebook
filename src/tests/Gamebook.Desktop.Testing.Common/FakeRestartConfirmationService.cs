using Gamebook.UI.Dialogs;

namespace Gamebook.Desktop.Tests;

internal sealed class FakeRestartConfirmationService(ConfirmationResult decision, List<string> events) : IRestartConfirmationService
{
    public Task<bool> ConfirmRestartAsync(Avalonia.Controls.Window? owner, string message, CancellationToken cancellationToken = default)
    {
        events.Add("confirm");
        return Task.FromResult(decision == ConfirmationResult.Confirmed);
    }
}
