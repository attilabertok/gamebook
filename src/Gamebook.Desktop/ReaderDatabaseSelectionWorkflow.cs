using Gamebook.Infrastructure.Persistence;
using Gamebook.UI;

namespace Gamebook.Desktop;

public sealed partial class ReaderDatabaseSelectionWorkflow
{
    private const string OpenDatabaseTitle = "Open Gamebook database";

    private readonly IDatabaseFilePicker filePicker;
    private readonly RecentBookHistory? recentBooks;
    private readonly Func<string, string?, CancellationToken, Task<GamebookDatabaseValidationResult>> prepareDatabaseAsync;

    public ReaderDatabaseSelectionWorkflow(
        IDatabaseFilePicker filePicker,
        GamebookDatabaseUpgradeService databaseUpgradeService,
        RecentBookHistory? recentBooks = null)
        : this(filePicker, GetPreparation(databaseUpgradeService))
    {
        this.recentBooks = recentBooks;
    }

    internal ReaderDatabaseSelectionWorkflow(
        IDatabaseFilePicker filePicker,
        Func<string, CancellationToken, Task<GamebookDatabaseValidationResult>> prepareDatabaseAsync)
        : this(filePicker, (path, _, ct) => prepareDatabaseAsync(path, ct))
    {
        ArgumentNullException.ThrowIfNull(prepareDatabaseAsync);
    }

    private ReaderDatabaseSelectionWorkflow(
        IDatabaseFilePicker filePicker,
        Func<string, string?, CancellationToken, Task<GamebookDatabaseValidationResult>> prepareDatabaseAsync)
    {
        this.filePicker = filePicker ?? throw new ArgumentNullException(nameof(filePicker));
        this.prepareDatabaseAsync = prepareDatabaseAsync
                                     ?? throw new ArgumentNullException(nameof(prepareDatabaseAsync));
    }

    public IReadOnlyList<string> RecentBooks => recentBooks?.Load() ?? [];

    public async Task OpenAsync(
        Func<string, CancellationToken, Task> activateDatabaseAsync,
        CancellationToken ct,
        string? activeDatabasePath = null)
    {
        ArgumentNullException.ThrowIfNull(activateDatabaseAsync);

        var databasePath = GetSelectedPath(
            await filePicker.PickExistingDatabaseAsync(OpenDatabaseTitle, ct, recentBooks?.SuggestedDirectory));
        if (databasePath is not null)
        {
            await OpenPathAsync(databasePath, activateDatabaseAsync, ct, activeDatabasePath);
        }
    }

    public async Task OpenPathAsync(
        string databasePath,
        Func<string, CancellationToken, Task> activateDatabaseAsync,
        CancellationToken ct,
        string? activeDatabasePath = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        ArgumentNullException.ThrowIfNull(activateDatabaseAsync);
        ct.ThrowIfCancellationRequested();
        if (IsAlreadyOpenOrThrow(GamebookDatabaseFileIdentity.FindSelectionConflict(databasePath, activeDatabasePath)))
        {
            return;
        }

        var preparation = await prepareDatabaseAsync(databasePath, activeDatabasePath, ct);
        preparation.ThrowIfCancellationRequested(ct);
        if (IsAlreadyOpenOrThrow(preparation))
        {
            return;
        }

        await activateDatabaseAsync(((GamebookDatabaseValidationResult.Valid)preparation).DatabasePath, ct);
    }

    private static Func<string, string?, CancellationToken, Task<GamebookDatabaseValidationResult>> GetPreparation(
        GamebookDatabaseUpgradeService databaseUpgradeService)
    {
        ArgumentNullException.ThrowIfNull(databaseUpgradeService);
        return databaseUpgradeService.PrepareForReaderAsync;
    }

    private static bool IsAlreadyOpenOrThrow(GamebookDatabaseValidationResult? result)
    {
        if (result is GamebookDatabaseValidationResult.Invalid invalid)
        {
            throw DescribeSelectionFailure(new InvalidOperationException(invalid.Error.Message));
        }

        return result is GamebookDatabaseValidationResult.AlreadyOpen;
    }

    private static string? GetSelectedPath(DatabaseFilePickerResult selection) =>
        selection switch
        {
            DatabaseFilePickerResult.Selected selected => selected.Path,
            DatabaseFilePickerResult.Cancelled => null,
            DatabaseFilePickerResult.Unavailable => throw DescribeSelectionFailure(new InvalidOperationException(ErrorMessage.OpeningUnavailableMessage)),
            DatabaseFilePickerResult.NonLocal => throw DescribeSelectionFailure(new InvalidOperationException(ErrorMessage.NonLocalSelectionMessage)),
            _ => throw new InvalidOperationException(ErrorMessage.TheDatabaseSelectionResultIsNotRecognized),
        };
}
