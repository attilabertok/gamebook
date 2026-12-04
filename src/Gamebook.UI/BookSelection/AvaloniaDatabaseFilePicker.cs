using Avalonia.Platform.Storage;

namespace Gamebook.UI.BookSelection;

public sealed class AvaloniaDatabaseFilePicker(IStorageProvider storageProvider) : IDatabaseFilePicker
{
    private static readonly FilePickerFileType DatabaseFileType = new("Gamebook databases")
    {
        Patterns = ["*.db",],
    };

    private readonly IStorageProvider storageProvider =
        storageProvider ?? throw new ArgumentNullException(nameof(storageProvider));

    public async Task<DatabaseFilePickerResult> PickExistingDatabaseAsync(
        string title,
        string? suggestedDirectory = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);

        if (!storageProvider.CanOpen)
        {
            return new DatabaseFilePickerResult.Unavailable();
        }

        cancellationToken.ThrowIfCancellationRequested();
        using var folder = await ResolveSuggestedFolderAsync(suggestedDirectory);
        cancellationToken.ThrowIfCancellationRequested();

        var files = await storageProvider.OpenFilePickerAsync(
            new FilePickerOpenOptions
            {
                Title = title,
                AllowMultiple = false,
                FileTypeFilter = [DatabaseFileType,],
                SuggestedStartLocation = folder,
            });
        cancellationToken.ThrowIfCancellationRequested();

        return files.Count == 0
            ? new DatabaseFilePickerResult.Cancelled()
            : ToResult(files[0]);
    }

    public async Task<DatabaseFilePickerResult> PickNewDatabaseAsync(string title, CancellationToken cancellationToken = default)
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
        cancellationToken.ThrowIfCancellationRequested();

        return file is null
            ? new DatabaseFilePickerResult.Cancelled()
            : ToResult(file);
    }

    private static DatabaseFilePickerResult ToResult(IStorageFile file) =>
        file.TryGetLocalPath() is { } path
            ? new DatabaseFilePickerResult.Selected(path)
            : new DatabaseFilePickerResult.NonLocal();

    private async Task<IStorageFolder?> ResolveSuggestedFolderAsync(string? directory)
    {
        if (string.IsNullOrWhiteSpace(directory) || !Path.IsPathFullyQualified(directory))
        {
            return null;
        }

        try
        {
            return await storageProvider.TryGetFolderFromPathAsync(directory);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // The native dialog can still open in its default location if the provider cannot resolve the folder.
            return null;
        }
    }
}
