namespace Gamebook.UI;

public interface IDatabaseFilePicker
{
    /// <summary>Opens the database chooser. The native provider controls whether it honors the suggested directory.</summary>
    Task<DatabaseFilePickerResult> PickExistingDatabaseAsync(
        string title,
        CancellationToken ct,
        string? suggestedDirectory = null);

    Task<DatabaseFilePickerResult> PickNewDatabaseAsync(string title, CancellationToken ct);
}
