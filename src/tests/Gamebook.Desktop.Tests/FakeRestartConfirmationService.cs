namespace Gamebook.Desktop.Tests;

internal sealed class FakeRestartConfirmationService(bool shouldConfirm, List<string> events) : IRestartConfirmationService
{
    public Task<bool> ConfirmRestartAsync(Avalonia.Controls.Window? owner, string message, CancellationToken ct)
    {
        events.Add("confirm");
        return Task.FromResult(shouldConfirm);
    }
}
