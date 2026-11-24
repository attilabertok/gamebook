using Gamebook.Domain.Foundation;
using Gamebook.Infrastructure.Persistence;
using Gamebook.UI;
using Gamebook.UI.Operations;

namespace Gamebook.Desktop.Services;

public sealed class ReaderBookActions(
    Func<CancellationToken, Task<Option<string>>> selectBookAsync,
    Func<string, CancellationToken, Task> replaceBookAsync,
    IWindowOperationLifetime lifetime)
{
    public static async Task<Option<string>> SelectAsync(
        IDatabaseFilePicker picker,
        GamebookDatabaseUpgradeService databaseUpgradeService,
        string activeDatabasePath,
        CancellationToken ct)
    {
        var selected = Option<string>.None();
        await new ReaderDatabaseSelectionWorkflow(picker, databaseUpgradeService).OpenAsync(
            (path, _) =>
            {
                selected = Option<string>.Some(path);
                return Task.CompletedTask;
            },
            ct,
            activeDatabasePath);
        return selected;
    }

    public async Task<UiOperationOutcome> OpenAsync(CancellationToken ct)
    {
        var selected = Option<string>.None();
        await lifetime.TrackAsync(async ownedCt => selected = await selectBookAsync(ownedCt));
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
