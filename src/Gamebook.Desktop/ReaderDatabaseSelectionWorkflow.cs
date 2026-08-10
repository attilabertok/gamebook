using Gamebook.Infrastructure.Persistence;
using Avalonia.Platform.Storage;

namespace Gamebook.Desktop;

public interface IReaderDatabaseFilePicker
{
    Task<string?> PickExistingDatabaseAsync(CancellationToken ct);
}

public sealed class AvaloniaReaderDatabaseFilePicker(IStorageProvider storageProvider) : IReaderDatabaseFilePicker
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

    private static FilePickerFileType DatabaseFileType { get; } = new("Gamebook databases")
    {
        Patterns = ["*.db"]
    };
}

public sealed class ReaderDatabaseSelectionWorkflow
{
    private readonly IReaderDatabaseFilePicker filePicker;
    private readonly Func<string, CancellationToken, Task<GamebookDatabaseValidationResult>> validateDatabaseAsync;

    public ReaderDatabaseSelectionWorkflow(
        IReaderDatabaseFilePicker filePicker,
        GamebookDatabaseValidator databaseValidator)
        : this(filePicker, GetValidator(databaseValidator))
    {
    }

    internal ReaderDatabaseSelectionWorkflow(
        IReaderDatabaseFilePicker filePicker,
        Func<string, CancellationToken, Task<GamebookDatabaseValidationResult>> validateDatabaseAsync)
    {
        this.filePicker = filePicker ?? throw new ArgumentNullException(nameof(filePicker));
        this.validateDatabaseAsync = validateDatabaseAsync
                                     ?? throw new ArgumentNullException(nameof(validateDatabaseAsync));
    }

    private static Func<string, CancellationToken, Task<GamebookDatabaseValidationResult>> GetValidator(
        GamebookDatabaseValidator databaseValidator)
    {
        ArgumentNullException.ThrowIfNull(databaseValidator);
        return databaseValidator.ValidateForReader;
    }

    public async Task OpenAsync(
        Func<string, CancellationToken, Task> activateDatabaseAsync,
        CancellationToken ct)
    {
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

        await activateDatabaseAsync(databasePath, ct);
    }
}
