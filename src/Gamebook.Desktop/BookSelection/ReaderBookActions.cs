using Gamebook.Domain.Foundation;
using Gamebook.UI.Operations;
using Gamebook.UI.Windowing;

namespace Gamebook.Desktop.BookSelection;

public sealed class ReaderBookActions(
    Func<string?, CancellationToken, Task<Option<string>>> selectBookAsync,
    Func<string, CancellationToken, Task> replaceBookAsync,
    IWindowOperationLifetime lifetime)
{
    public async Task<UiOperationOutcome> OpenAsync(string? recentPath = null, CancellationToken cancellationToken = default)
    {
        var selected = Option<string>.None();
        await lifetime.TrackAsync(async ownedCt => selected = await selectBookAsync(recentPath, ownedCt));
        cancellationToken.ThrowIfCancellationRequested();

        // Replacement retires this lifetime; tracking it here would wait on itself.
        return await selected.Match(
            async path =>
            {
                await replaceBookAsync(path, cancellationToken);
                return UiOperationOutcome.Completed;
            },
            () => Task.FromResult(UiOperationOutcome.Cancelled));
    }
}
