using Gamebook.Editor.ViewModels;
using Gamebook.Infrastructure.Persistence;
using Gamebook.UI;

namespace Gamebook.Editor;

public sealed partial class EditorDatabaseSelectionWorkflow
{
    private const string OpenDatabaseTitle = "Open Gamebook database";
    private const string CreateDatabaseTitle = "Create Gamebook database";
    private const string OpeningUnavailableMessage = "Opening database files is not available on this system.";
    private const string CreatingUnavailableMessage = "Creating database files is not available on this system.";
    private const string NonLocalSelectionMessage = "The selected database must be a local file.";

    private readonly IDatabaseFilePicker filePicker;
    private readonly RecentBookHistory? recentBooks;
    private readonly Func<string, string?, CancellationToken, Task<GamebookDatabaseValidationResult>> prepareDatabaseAsync;
    private readonly Func<string, CancellationToken, Task<GamebookDatabaseCreationResult>> createDatabaseAsync;

    public EditorDatabaseSelectionWorkflow(
        IDatabaseFilePicker filePicker,
        GamebookDatabaseUpgradeService databaseUpgradeService,
        GamebookDatabaseCreator databaseCreator,
        RecentBookHistory? recentBooks = null)
        : this(
            filePicker,
            GetPreparation(databaseUpgradeService),
            GetCreator(databaseCreator))
    {
        this.recentBooks = recentBooks;
    }

    internal EditorDatabaseSelectionWorkflow(
        IDatabaseFilePicker filePicker,
        Func<string, CancellationToken, Task<GamebookDatabaseValidationResult>> prepareDatabaseAsync,
        Func<string, CancellationToken, Task<GamebookDatabaseCreationResult>> createDatabaseAsync)
        : this(filePicker, (path, _, ct) => prepareDatabaseAsync(path, ct), createDatabaseAsync)
    {
        ArgumentNullException.ThrowIfNull(prepareDatabaseAsync);
    }

    private EditorDatabaseSelectionWorkflow(
        IDatabaseFilePicker filePicker,
        Func<string, string?, CancellationToken, Task<GamebookDatabaseValidationResult>> prepareDatabaseAsync,
        Func<string, CancellationToken, Task<GamebookDatabaseCreationResult>> createDatabaseAsync)
    {
        this.filePicker = filePicker ?? throw new ArgumentNullException(nameof(filePicker));
        this.prepareDatabaseAsync = prepareDatabaseAsync
                                     ?? throw new ArgumentNullException(nameof(prepareDatabaseAsync));
        this.createDatabaseAsync = createDatabaseAsync
                                   ?? throw new ArgumentNullException(nameof(createDatabaseAsync));
    }

    public IReadOnlyList<string> RecentBooks => recentBooks?.Load() ?? [];

    public async Task OpenAsync(
        bool hasUnsavedChanges,
        Func<CancellationToken, Task<bool>> confirmDiscardChangesAsync,
        Func<string, CancellationToken, Task> activateDatabaseAsync,
        CancellationToken ct,
        string? activeDatabasePath = null)
    {
        ArgumentNullException.ThrowIfNull(confirmDiscardChangesAsync);
        ArgumentNullException.ThrowIfNull(activateDatabaseAsync);

        var databasePath = GetSelectedPath(
            await filePicker.PickExistingDatabaseAsync(OpenDatabaseTitle, ct, recentBooks?.SuggestedDirectory),
            OpeningUnavailableMessage);
        if (databasePath is not null)
        {
            await OpenPathAsync(
                databasePath,
                hasUnsavedChanges ? DraftState.Unsaved : DraftState.Clean,
                confirmDiscardChangesAsync,
                activateDatabaseAsync,
                ct,
                activeDatabasePath);
        }
    }

    public async Task OpenPathAsync(
        string databasePath,
        DraftState draftState,
        Func<CancellationToken, Task<bool>> confirmDiscardChangesAsync,
        Func<string, CancellationToken, Task> activateDatabaseAsync,
        CancellationToken ct,
        string? activeDatabasePath = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        ArgumentNullException.ThrowIfNull(confirmDiscardChangesAsync);
        ArgumentNullException.ThrowIfNull(activateDatabaseAsync);
        ct.ThrowIfCancellationRequested();
        if (IsAlreadyOpenOrThrow(GamebookDatabaseFileIdentity.FindSelectionConflict(databasePath, activeDatabasePath)))
        {
            return;
        }

        if (draftState == DraftState.Unsaved)
        {
            if (!await confirmDiscardChangesAsync(ct))
            {
                return;
            }

            ct.ThrowIfCancellationRequested();
            if (IsAlreadyOpenOrThrow(GamebookDatabaseFileIdentity.FindSelectionConflict(databasePath, activeDatabasePath)))
            {
                return;
            }
        }

        var preparation = await prepareDatabaseAsync(databasePath, activeDatabasePath, ct);
        preparation.ThrowIfCancellationRequested(ct);
        if (IsAlreadyOpenOrThrow(preparation))
        {
            return;
        }

        await activateDatabaseAsync(((GamebookDatabaseValidationResult.Valid)preparation).DatabasePath, ct);
    }

    public async Task NewAsync(
        bool hasUnsavedChanges,
        Func<CancellationToken, Task<bool>> confirmDiscardChangesAsync,
        Func<string, CancellationToken, Task> activateDatabaseAsync,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(confirmDiscardChangesAsync);
        ArgumentNullException.ThrowIfNull(activateDatabaseAsync);

        var databasePath = GetSelectedPath(
            await filePicker.PickNewDatabaseAsync(CreateDatabaseTitle, ct),
            CreatingUnavailableMessage);
        if (databasePath is null)
        {
            return;
        }

        if (File.Exists(databasePath))
        {
            throw DescribeSelectionFailure(new InvalidOperationException(
                "A database already exists at the selected path. Choose another name."));
        }

        if (hasUnsavedChanges && !await confirmDiscardChangesAsync(ct))
        {
            return;
        }

        var creation = await createDatabaseAsync(databasePath, ct);
        if (creation is GamebookDatabaseCreationResult.Failed failed)
        {
            throw DescribeCreationFailure(new InvalidOperationException(failed.Error.Message));
        }

        await activateDatabaseAsync(databasePath, ct);
    }

    private static Func<string, string?, CancellationToken, Task<GamebookDatabaseValidationResult>> GetPreparation(
        GamebookDatabaseUpgradeService databaseUpgradeService)
    {
        ArgumentNullException.ThrowIfNull(databaseUpgradeService);
        return databaseUpgradeService.PrepareForEditorAsync;
    }

    private static bool IsAlreadyOpenOrThrow(GamebookDatabaseValidationResult? result)
    {
        if (result is GamebookDatabaseValidationResult.Invalid invalid)
        {
            throw DescribeSelectionFailure(new InvalidOperationException(invalid.Error.Message));
        }

        return result is GamebookDatabaseValidationResult.AlreadyOpen;
    }

    private static Func<string, CancellationToken, Task<GamebookDatabaseCreationResult>> GetCreator(
        GamebookDatabaseCreator databaseCreator)
    {
        ArgumentNullException.ThrowIfNull(databaseCreator);
        return databaseCreator.Create;
    }

    private static string? GetSelectedPath(
        DatabaseFilePickerResult selection,
        string unavailableMessage) =>
        selection switch
        {
            DatabaseFilePickerResult.Selected selected => selected.Path,
            DatabaseFilePickerResult.Cancelled => null,
            DatabaseFilePickerResult.Unavailable => throw DescribeSelectionFailure(new InvalidOperationException(unavailableMessage)),
            DatabaseFilePickerResult.NonLocal => throw DescribeSelectionFailure(new InvalidOperationException(NonLocalSelectionMessage)),
            _ => throw new InvalidOperationException("The database selection result is not recognized."),
        };
}
