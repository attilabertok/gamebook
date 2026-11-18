using Gamebook.Infrastructure.Persistence;
using Gamebook.UI;

namespace Gamebook.Desktop;

public sealed partial class ReaderDatabaseSelectionWorkflow
{
    private const string OpenDatabaseTitle = "Open Gamebook database";

    private readonly IDatabaseFilePicker filePicker;
    private readonly Func<string, CancellationToken, Task<GamebookDatabaseValidationResult>> validateDatabaseAsync;

    public ReaderDatabaseSelectionWorkflow(
        IDatabaseFilePicker filePicker,
        GamebookDatabaseValidator databaseValidator)
        : this(filePicker, GetValidator(databaseValidator))
    {
    }

    internal ReaderDatabaseSelectionWorkflow(
        IDatabaseFilePicker filePicker,
        Func<string, CancellationToken, Task<GamebookDatabaseValidationResult>> validateDatabaseAsync)
    {
        this.filePicker = filePicker ?? throw new ArgumentNullException(nameof(filePicker));
        this.validateDatabaseAsync = validateDatabaseAsync
                                     ?? throw new ArgumentNullException(nameof(validateDatabaseAsync));
    }

    public async Task OpenAsync(
        Func<string, CancellationToken, Task> activateDatabaseAsync,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(activateDatabaseAsync);

        var databasePath = GetSelectedPath(
            await filePicker.PickExistingDatabaseAsync(OpenDatabaseTitle, ct));
        if (databasePath is null)
        {
            return;
        }

        var validation = await validateDatabaseAsync(databasePath, ct);
        if (validation is GamebookDatabaseValidationResult.Invalid invalid)
        {
            throw DescribeSelectionFailure(new InvalidOperationException(invalid.Error.Message));
        }

        await activateDatabaseAsync(databasePath, ct);
    }

    private static Func<string, CancellationToken, Task<GamebookDatabaseValidationResult>> GetValidator(
        GamebookDatabaseValidator databaseValidator)
    {
        ArgumentNullException.ThrowIfNull(databaseValidator);
        return GamebookDatabaseValidator.ValidateForReader;
    }

    private static string? GetSelectedPath(DatabaseFilePickerResult selection) =>
        selection switch
        {
            DatabaseFilePickerResult.Selected selected => selected.Path,
            DatabaseFilePickerResult.Cancelled => null,
            DatabaseFilePickerResult.Unavailable => throw DescribeSelectionFailure(new InvalidOperationException(ErrorMessage.OpeningUnavailableMessage)),
            DatabaseFilePickerResult.NonLocal => throw DescribeSelectionFailure(new InvalidOperationException(ErrorMessage.NonLocalSelectionMessage)),
            _ => throw new InvalidOperationException(ErrorMessage.TheDatabaseSelectionResultIsNotRecognized),
        };
}
