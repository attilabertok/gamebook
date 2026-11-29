namespace Gamebook.Desktop.Tests;

internal sealed class FakeErrorDialogService(List<string> errors) : IErrorDialogService
{
    public Task ShowErrorAsync(string message, CancellationToken cancellationToken = default)
    {
        errors.Add(message);
        return Task.CompletedTask;
    }
}
