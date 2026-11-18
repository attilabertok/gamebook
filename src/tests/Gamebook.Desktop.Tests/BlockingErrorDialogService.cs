namespace Gamebook.Desktop.Tests;

internal sealed class BlockingErrorDialogService(List<string> events) : IErrorDialogService
{
    private readonly TaskCompletionSource shown = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource release = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public async Task ShowErrorAsync(string message, CancellationToken ct)
    {
        events.Add($"error:{message}");
        shown.TrySetResult();
        await release.Task.WaitAsync(ct);
        events.Add("error-dismissed");
    }

    public Task WaitUntilShownAsync(CancellationToken ct) => shown.Task.WaitAsync(ct);

    public void Release() => release.TrySetResult();
}
