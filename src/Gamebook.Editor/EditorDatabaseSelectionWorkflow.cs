using Gamebook.Infrastructure.Persistence;
using Avalonia.Platform.Storage;

namespace Gamebook.Editor;

public interface IEditorDatabaseFilePicker
{
    Task<string?> PickExistingDatabaseAsync(CancellationToken ct);

    Task<string?> PickNewDatabaseAsync(CancellationToken ct);
}

public sealed class AvaloniaEditorDatabaseFilePicker(IStorageProvider storageProvider) : IEditorDatabaseFilePicker
{
    private readonly IStorageProvider storageProvider =
        storageProvider ?? throw new ArgumentNullException(nameof(storageProvider));

    public async Task<string?> PickExistingDatabaseAsync(CancellationToken ct)
    {
        if (!storageProvider.CanOpen)
        {
            throw new InvalidOperationException("Opening database files is not available on this system.");
        }

        var files = await storageProvider.OpenFilePickerAsync(
            new FilePickerOpenOptions
            {
                Title = "Open Gamebook database",
                AllowMultiple = false,
                FileTypeFilter = [DatabaseFileType]
            });
        ct.ThrowIfCancellationRequested();

        if (files.Count == 0)
        {
            return null;
        }

        return files[0].TryGetLocalPath()
            ?? throw new InvalidOperationException("The selected database must be a local file.");
    }

    public async Task<string?> PickNewDatabaseAsync(CancellationToken ct)
    {
        if (!storageProvider.CanSave)
        {
            throw new InvalidOperationException("Creating database files is not available on this system.");
        }

        var file = await storageProvider.SaveFilePickerAsync(
            new FilePickerSaveOptions
            {
                Title = "Create Gamebook database",
                DefaultExtension = "db",
                FileTypeChoices = [DatabaseFileType]
            });
        ct.ThrowIfCancellationRequested();

        return file?.TryGetLocalPath()
            ?? (file is null
                ? null
                : throw new InvalidOperationException("The selected database must be a local file."));
    }

    private static FilePickerFileType DatabaseFileType { get; } = new("Gamebook databases")
    {
        Patterns = ["*.db"]
    };
}

public sealed class EditorDatabaseSelectionWorkflow
{
    private readonly IEditorDatabaseFilePicker filePicker;
    private readonly Func<string, CancellationToken, Task<GamebookDatabaseValidationResult>> validateDatabaseAsync;
    private readonly Func<string, CancellationToken, Task<GamebookDatabaseCreationResult>> createDatabaseAsync;

    public EditorDatabaseSelectionWorkflow(
        IEditorDatabaseFilePicker filePicker,
        GamebookDatabaseValidator databaseValidator,
        GamebookDatabaseCreator databaseCreator)
        : this(
            filePicker,
            GetValidator(databaseValidator),
            GetCreator(databaseCreator))
    {
    }

    internal EditorDatabaseSelectionWorkflow(
        IEditorDatabaseFilePicker filePicker,
        Func<string, CancellationToken, Task<GamebookDatabaseValidationResult>> validateDatabaseAsync,
        Func<string, CancellationToken, Task<GamebookDatabaseCreationResult>> createDatabaseAsync)
    {
        this.filePicker = filePicker ?? throw new ArgumentNullException(nameof(filePicker));
        this.validateDatabaseAsync = validateDatabaseAsync
                                     ?? throw new ArgumentNullException(nameof(validateDatabaseAsync));
        this.createDatabaseAsync = createDatabaseAsync
                                   ?? throw new ArgumentNullException(nameof(createDatabaseAsync));
    }

    private static Func<string, CancellationToken, Task<GamebookDatabaseValidationResult>> GetValidator(
        GamebookDatabaseValidator databaseValidator)
    {
        ArgumentNullException.ThrowIfNull(databaseValidator);
        return databaseValidator.ValidateForEditor;
    }

    private static Func<string, CancellationToken, Task<GamebookDatabaseCreationResult>> GetCreator(
        GamebookDatabaseCreator databaseCreator)
    {
        ArgumentNullException.ThrowIfNull(databaseCreator);
        return databaseCreator.Create;
    }

    public async Task OpenAsync(
        bool hasUnsavedChanges,
        Func<CancellationToken, Task<bool>> confirmDiscardChangesAsync,
        Func<string, CancellationToken, Task> activateDatabaseAsync,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(confirmDiscardChangesAsync);
        ArgumentNullException.ThrowIfNull(activateDatabaseAsync);

        var databasePath = await filePicker.PickExistingDatabaseAsync(ct);
        if (databasePath is null)
        {
            return;
        }

        var validation = await validateDatabaseAsync(databasePath, ct);
        if (validation is GamebookDatabaseValidationResult.Invalid invalid)
        {
            throw new InvalidOperationException(invalid.Error.Message);
        }

        if (hasUnsavedChanges && !await confirmDiscardChangesAsync(ct))
        {
            return;
        }

        await activateDatabaseAsync(databasePath, ct);
    }

    public async Task NewAsync(
        bool hasUnsavedChanges,
        Func<CancellationToken, Task<bool>> confirmDiscardChangesAsync,
        Func<string, CancellationToken, Task> activateDatabaseAsync,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(confirmDiscardChangesAsync);
        ArgumentNullException.ThrowIfNull(activateDatabaseAsync);

        var databasePath = await filePicker.PickNewDatabaseAsync(ct);
        if (databasePath is null)
        {
            return;
        }

        if (File.Exists(databasePath))
        {
            throw new InvalidOperationException(
                "A database already exists at the selected path. Choose another name.");
        }

        if (hasUnsavedChanges && !await confirmDiscardChangesAsync(ct))
        {
            return;
        }

        var creation = await createDatabaseAsync(databasePath, ct);
        if (creation is GamebookDatabaseCreationResult.Failed failed)
        {
            throw new InvalidOperationException(failed.Error.Message);
        }

        await activateDatabaseAsync(databasePath, ct);
    }
}
