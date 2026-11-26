using Gamebook.Domain.Foundation;
using Gamebook.UI;
using Gamebook.UI.Operations;

namespace Gamebook.Desktop.Services;

public sealed class ReaderBookActions(
    Func<string?, CancellationToken, Task<Option<string>>> selectBookAsync,
    Func<string, CancellationToken, Task> replaceBookAsync,
    IWindowOperationLifetime lifetime)
{
    public static async Task<Option<string>> SelectAsync(
        ReaderDatabaseSelectionWorkflow workflow,
        string? recentPath,
        string activeDatabasePath,
        CancellationToken ct)
    {
        var selected = Option<string>.None();
        Task Select(string path, CancellationToken selectionToken)
        {
            selected = Option<string>.Some(path);
            return Task.CompletedTask;
        }

        if (recentPath is null)
        {
            await workflow.OpenAsync(Select, ct, activeDatabasePath);
        }
        else
        {
            await workflow.OpenPathAsync(recentPath, Select, ct, activeDatabasePath);
        }

        return selected;
    }

    public async Task<UiOperationOutcome> OpenAsync(CancellationToken ct, string? recentPath = null)
    {
        var selected = Option<string>.None();
        await lifetime.TrackAsync(async ownedCt => selected = await selectBookAsync(recentPath, ownedCt));
        ct.ThrowIfCancellationRequested();

        // Replacement retires this lifetime; tracking it here would wait on itself.
        return await selected.Match(
            async path =>
            {
                await replaceBookAsync(path, ct);
                return UiOperationOutcome.Completed;
            },
            () => Task.FromResult(UiOperationOutcome.Cancelled));
    }
}
