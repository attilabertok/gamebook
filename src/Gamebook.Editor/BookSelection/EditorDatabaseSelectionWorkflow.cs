using Avalonia.Platform.Storage;
using Gamebook.Editor.Drafts;
using Gamebook.Infrastructure.BookFiles.Creation;
using Gamebook.Infrastructure.BookFiles.Upgrades;
using Gamebook.Infrastructure.BookFiles.Validation;
using Gamebook.Infrastructure.BookPreferences.RecentBooks;
using Gamebook.UI.BookSelection;

namespace Gamebook.Editor.BookSelection;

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

    public static Func<IStorageProvider, EditorDatabaseSelectionWorkflow> CreateWindowFactory(
        GamebookDatabaseUpgradeService databaseUpgradeService,
        GamebookDatabaseCreator databaseCreator,
        RecentBookHistory? recentBooks = null) =>
        provider => new EditorDatabaseSelectionWorkflow(
            new AvaloniaDatabaseFilePicker(provider), databaseUpgradeService, databaseCreator, recentBooks);

    public async Task OpenAsync(
        EditorBookSwitch bookSwitch,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(bookSwitch);

        var databasePath = GetSelectedPath(
            await filePicker.PickExistingDatabaseAsync(OpenDatabaseTitle, recentBooks?.SuggestedDirectory, cancellationToken),
            OpeningUnavailableMessage);
        if (databasePath is not null)
        {
            await OpenPathAsync(databasePath, bookSwitch, cancellationToken);
        }
    }

    public async Task OpenPathAsync(
        string databasePath,
        EditorBookSwitch bookSwitch,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        ArgumentNullException.ThrowIfNull(bookSwitch);
        cancellationToken.ThrowIfCancellationRequested();
        if (IsAlreadyOpenOrThrow(GamebookDatabaseFileIdentity.FindSelectionConflict(databasePath, bookSwitch.ActiveDatabasePath)))
        {
            return;
        }

        if (bookSwitch.DraftState == DraftState.Unsaved)
        {
            if (!await bookSwitch.ConfirmDiscardChangesAsync(cancellationToken))
            {
                return;
            }

            cancellationToken.ThrowIfCancellationRequested();
            if (IsAlreadyOpenOrThrow(GamebookDatabaseFileIdentity.FindSelectionConflict(databasePath, bookSwitch.ActiveDatabasePath)))
            {
                return;
            }
        }

        var preparation = await prepareDatabaseAsync(databasePath, bookSwitch.ActiveDatabasePath, cancellationToken);
        preparation.ThrowIfCancellationRequested(cancellationToken);
        if (IsAlreadyOpenOrThrow(preparation))
        {
            return;
        }

        await bookSwitch.ActivateDatabaseAsync(((GamebookDatabaseValidationResult.Valid)preparation).DatabasePath, cancellationToken);
    }

    public async Task NewAsync(
        EditorBookSwitch bookSwitch,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(bookSwitch);

        var databasePath = GetSelectedPath(
            await filePicker.PickNewDatabaseAsync(CreateDatabaseTitle, cancellationToken),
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

        if (bookSwitch.DraftState == DraftState.Unsaved && !await bookSwitch.ConfirmDiscardChangesAsync(cancellationToken))
        {
            return;
        }

        var creation = await createDatabaseAsync(databasePath, cancellationToken);
        if (creation is GamebookDatabaseCreationResult.Failed failed)
        {
            throw DescribeCreationFailure(new InvalidOperationException(failed.Error.Message));
        }

        await bookSwitch.ActivateDatabaseAsync(databasePath, cancellationToken);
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
