using Gamebook.Application.Reading;
using Gamebook.Application.StartingEntry;
using Gamebook.Domain.Entries;
using Gamebook.Domain.Errors;
using Gamebook.Domain.Foundation;
using Gamebook.UI.Operations;
using Microsoft.Extensions.Logging;

namespace Gamebook.Desktop.StartingEntry;

public sealed partial class ReaderStartupWorkflow
{
    private readonly IEntrySource entrySource;
    private readonly IGamebookStartEntryStore startEntryStore;

    public ReaderStartupWorkflow(IEntrySource entrySource, IGamebookStartEntryStore startEntryStore, ILoggerFactory loggerFactory)
    {
        this.entrySource = entrySource ?? throw new ArgumentNullException(nameof(entrySource));
        this.startEntryStore = startEntryStore ?? throw new ArgumentNullException(nameof(startEntryStore));
        this.loggerFactory = loggerFactory ?? throw new ArgumentNullException(nameof(loggerFactory));
    }

    internal async Task<EntryPickerViewModel> CreatePickerAsync(CancellationToken cancellationToken = default)
    {
        var entries = ExpectSuccess(await entrySource.GetEntryIds(cancellationToken), ErrorMessage.CouldNotLoadEntryIds);
        var persisted = await LoadStartAsync(cancellationToken);
        return EntryPickerViewModel.Create(entries, persisted, CreatePickerLogger());
    }

    internal async Task<Option<EntryId>> LoadStartAsync(CancellationToken cancellationToken = default) =>
        ExpectSuccess(await startEntryStore.LoadStartEntry(cancellationToken), ErrorMessage.CouldNotLoadTheConfiguredStartEntry);

    internal async Task InitializeAsync(
        EntryId selectedStart,
        BusyStateCapability busy,
        Func<CancellationToken, Task> loadStoryAsync,
        CancellationToken cancellationToken = default)
    {
        var previousStart = await LoadStartAsync(cancellationToken);
        await busy.RunAsync(async () =>
        {
            _ = ExpectSuccess(
                await startEntryStore.SaveStartEntry(Option<EntryId>.Some(selectedStart), cancellationToken),
                ErrorMessage.CouldNotSaveTheConfiguredStartEntry);
            try
            {
                await loadStoryAsync(cancellationToken);
            }
            catch (Exception failure)
            {
                await RestorePreviousStartEntryWithoutMaskingFailureAsync(previousStart, failure);
                throw;
            }
        });
    }

    private static T ExpectSuccess<T>(Result<T, ReaderErrorBase> result, string message) =>
        result.Match(
            onSuccess: static value => value,
            onFailure: error => throw DescribeExpectedFailure(new InvalidOperationException($"{message} {FormatError(error)}"), error));

    private static string FormatError(ReaderErrorBase error) =>
        error switch
        {
            EntryNotFound notFound => ErrorMessage.CreateMissingEntryMessage(notFound),
            DatabaseFailure failure => failure.Message,
            _ => error.ToString() ?? ErrorMessage.UnknownReaderError,
        };

    private async Task RestorePreviousStartEntryWithoutMaskingFailureAsync(
        Option<EntryId> previousStart,
        Exception initializationFailure)
    {
        try
        {
            _ = ExpectSuccess(
                await startEntryStore.SaveStartEntry(previousStart, CancellationToken.None), ErrorMessage.CouldNotRestoreThePreviousConfiguredStartEntry);
        }
        catch (Exception rollbackFailure)
        {
            initializationFailure.Data[ErrorMessage.StartEntryRollbackFailure] = rollbackFailure;
        }
    }
}
