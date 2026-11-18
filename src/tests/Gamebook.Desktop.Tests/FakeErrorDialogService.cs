namespace Gamebook.Desktop.Tests;

internal sealed class FakeErrorDialogService(List<string> errors) : IErrorDialogService
{
    public Task ShowErrorAsync(string message, CancellationToken ct)
    {
        errors.Add(message);
        return Task.CompletedTask;
    }
}
