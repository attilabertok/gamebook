using Gamebook.Desktop.Dialogs;

namespace Gamebook.Desktop.Tests.Component.Reading;

internal sealed class BlockingErrorDialogService(List<string> events) : IErrorDialogService
{
    private readonly TaskCompletionSource shown = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource release = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public async Task ShowErrorAsync(string message, CancellationToken cancellationToken = default)
    {
        events.Add($"error:{message}");
        shown.TrySetResult();
        await release.Task.WaitAsync(cancellationToken);
        events.Add("error-dismissed");
    }

    public Task WaitUntilShownAsync(CancellationToken cancellationToken = default) => shown.Task.WaitAsync(cancellationToken);

    public void Release() => release.TrySetResult();
}
