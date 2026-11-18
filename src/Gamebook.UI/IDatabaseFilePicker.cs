namespace Gamebook.UI;

public interface IDatabaseFilePicker
{
    Task<DatabaseFilePickerResult> PickExistingDatabaseAsync(string title, CancellationToken ct);

    Task<DatabaseFilePickerResult> PickNewDatabaseAsync(string title, CancellationToken ct);
}
