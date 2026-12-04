namespace Gamebook.UI.BookSelection;

public interface IDatabaseFilePicker
{
    /// <summary>Opens the database chooser. The native provider controls whether it honors the suggested directory.</summary>
    Task<DatabaseFilePickerResultBase> PickExistingDatabaseAsync(
        string title,
        string? suggestedDirectory = null,
        CancellationToken cancellationToken = default);

    Task<DatabaseFilePickerResultBase> PickNewDatabaseAsync(string title, CancellationToken cancellationToken = default);
}
