using Avalonia.Platform.Storage;

namespace Gamebook.UI;

public sealed class AvaloniaDatabaseFilePicker(IStorageProvider storageProvider) : IDatabaseFilePicker
{
    private static readonly FilePickerFileType DatabaseFileType = new("Gamebook databases")
    {
        Patterns = ["*.db",],
    };

    private readonly IStorageProvider storageProvider =
        storageProvider ?? throw new ArgumentNullException(nameof(storageProvider));

    public async Task<DatabaseFilePickerResult> PickExistingDatabaseAsync(string title, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);

        if (!storageProvider.CanOpen)
        {
            return new DatabaseFilePickerResult.Unavailable();
        }

        var files = await storageProvider.OpenFilePickerAsync(
            new FilePickerOpenOptions
            {
                Title = title,
                AllowMultiple = false,
                FileTypeFilter = [DatabaseFileType,],
            });
        ct.ThrowIfCancellationRequested();

        return files.Count == 0
            ? new DatabaseFilePickerResult.Cancelled()
            : ToResult(files[0]);
    }

    public async Task<DatabaseFilePickerResult> PickNewDatabaseAsync(string title, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);

        if (!storageProvider.CanSave)
        {
            return new DatabaseFilePickerResult.Unavailable();
        }

        var file = await storageProvider.SaveFilePickerAsync(
            new FilePickerSaveOptions
            {
                Title = title,
                DefaultExtension = "db",
                FileTypeChoices = [DatabaseFileType,],
            });
        ct.ThrowIfCancellationRequested();

        return file is null
            ? new DatabaseFilePickerResult.Cancelled()
            : ToResult(file);
    }

    private static DatabaseFilePickerResult ToResult(IStorageFile file) =>
        file.TryGetLocalPath() is { } path
            ? new DatabaseFilePickerResult.Selected(path)
            : new DatabaseFilePickerResult.NonLocal();
}
