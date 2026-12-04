using Gamebook.Domain.Foundation;
using Gamebook.Infrastructure.BookFiles.Upgrades;
using Gamebook.Infrastructure.BookFiles.Validation;
using Gamebook.Infrastructure.BookPreferences.RecentBooks;
using Gamebook.UI.BookSelection;

namespace Gamebook.Desktop.BookSelection;

public sealed partial class ReaderDatabaseSelectionWorkflow
{
    private const string OpenDatabaseTitle = "Open Gamebook database";

    private readonly IDatabaseFilePicker filePicker;
    private readonly string? activeDatabasePath;
    private readonly RecentBookHistory? recentBooks;
    private readonly Func<string, string?, CancellationToken, Task<GamebookDatabaseValidationResultBase>> prepareDatabaseAsync;

    public ReaderDatabaseSelectionWorkflow(
        IDatabaseFilePicker filePicker,
        GamebookDatabaseUpgradeService databaseUpgradeService,
        string? activeDatabasePath = null,
        RecentBookHistory? recentBooks = null)
        : this(filePicker, GetPreparation(databaseUpgradeService), activeDatabasePath)
    {
        this.recentBooks = recentBooks;
    }

    internal ReaderDatabaseSelectionWorkflow(
        IDatabaseFilePicker filePicker,
        Func<string, CancellationToken, Task<GamebookDatabaseValidationResultBase>> prepareDatabaseAsync,
        string? activeDatabasePath = null)
        : this(filePicker, (path, _, ct) => prepareDatabaseAsync(path, ct), activeDatabasePath)
    {
        ArgumentNullException.ThrowIfNull(prepareDatabaseAsync);
    }

    private ReaderDatabaseSelectionWorkflow(
        IDatabaseFilePicker filePicker,
        Func<string, string?, CancellationToken, Task<GamebookDatabaseValidationResultBase>> prepareDatabaseAsync,
        string? activeDatabasePath)
    {
        this.filePicker = filePicker ?? throw new ArgumentNullException(nameof(filePicker));
        this.activeDatabasePath = activeDatabasePath;
        this.prepareDatabaseAsync = prepareDatabaseAsync
                                     ?? throw new ArgumentNullException(nameof(prepareDatabaseAsync));
    }

    public IReadOnlyList<string> RecentBooks => recentBooks?.Load() ?? [];

    public async Task<Option<string>> SelectAsync(string? recentPath = null, CancellationToken cancellationToken = default)
    {
        var databasePath = recentPath ?? GetSelectedPath(
            await filePicker.PickExistingDatabaseAsync(OpenDatabaseTitle, recentBooks?.SuggestedDirectory, cancellationToken));
        if (databasePath is null)
        {
            return Option<string>.None();
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        cancellationToken.ThrowIfCancellationRequested();
        if (IsAlreadyOpenOrThrow(GamebookDatabaseFileIdentity.FindSelectionConflict(databasePath, activeDatabasePath)))
        {
            return Option<string>.None();
        }

        var preparation = await prepareDatabaseAsync(databasePath, activeDatabasePath, cancellationToken);
        preparation.ThrowIfCancellationRequested(cancellationToken);
        if (IsAlreadyOpenOrThrow(preparation))
        {
            return Option<string>.None();
        }

        return Option<string>.Some(((GamebookDatabaseValidationResultBase.Valid)preparation).DatabasePath);
    }

    private static Func<string, string?, CancellationToken, Task<GamebookDatabaseValidationResultBase>> GetPreparation(
        GamebookDatabaseUpgradeService databaseUpgradeService)
    {
        ArgumentNullException.ThrowIfNull(databaseUpgradeService);
        return databaseUpgradeService.PrepareForReaderAsync;
    }

    private static bool IsAlreadyOpenOrThrow(GamebookDatabaseValidationResultBase? result)
    {
        if (result is GamebookDatabaseValidationResultBase.Invalid invalid)
        {
            throw DescribeSelectionFailure(new InvalidOperationException(invalid.Error.Message));
        }

        return result is GamebookDatabaseValidationResultBase.AlreadyOpen;
    }

    private static string? GetSelectedPath(DatabaseFilePickerResultBase selection) =>
        selection switch
        {
            DatabaseFilePickerResultBase.Selected selected => selected.Path,
            DatabaseFilePickerResultBase.Cancelled => null,
            DatabaseFilePickerResultBase.Unavailable => throw DescribeSelectionFailure(new InvalidOperationException(ErrorMessage.OpeningUnavailableMessage)),
            DatabaseFilePickerResultBase.NonLocal => throw DescribeSelectionFailure(new InvalidOperationException(ErrorMessage.NonLocalSelectionMessage)),
            _ => throw new InvalidOperationException(ErrorMessage.TheDatabaseSelectionResultIsNotRecognized),
        };
}
