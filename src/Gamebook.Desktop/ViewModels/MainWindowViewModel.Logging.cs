using GameBook.Common.Logging;
using Gamebook.Domain.Errors;
using Gamebook.Domain.Ids;
using Gamebook.UI.Operations;
using Microsoft.Extensions.Logging;

namespace Gamebook.Desktop.ViewModels;

public sealed partial class MainWindowViewModel
{
    private readonly ILoggerFactory loggerFactory;

    private static Exception DescribeExpectedFailure(Exception exception, ReaderError error) => OperationFailureLogging.MarkExpected(exception, error.GetType().Name);

    private static Exception DescribeStateRejection(Exception exception) => OperationFailureLogging.MarkExpected(exception, "ReaderStateRejected");

    [LoggerMessage(EventId = 3001, Level = LogLevel.Information, Message = "Reading started at entry {EntryKey}")]
    private static partial void ReadingStarted(ILogger logger, string entryKey);

    [LoggerMessage(EventId = 3002, Level = LogLevel.Information, Message = "Reading restarted at entry {EntryKey}")]
    private static partial void ReadingRestarted(ILogger logger, string entryKey);

    [LoggerMessage(EventId = 3003, Level = LogLevel.Debug, Message = "Choice target requested: {EntryKey}")]
    private static partial void ChoiceRequested(ILogger logger, string entryKey);

    [LoggerMessage(EventId = 3004, Level = LogLevel.Warning, Message = "Character palette unavailable; using default text colours: {FailureKind}")]
    private static partial void PaletteUnavailable(ILogger logger, string failureKind);

    [LoggerMessage(EventId = 3005, Level = LogLevel.Warning, Message = "Character palette unavailable; using default text colours")]
    private static partial void PaletteLoadFailure(ILogger logger, Exception exception);

    [LoggerMessage(EventId = 3006, Level = LogLevel.Error, Message = "Previous starting entry could not be restored after initialization failed")]
    private static partial void RollbackFailure(ILogger logger, Exception exception);

    private ILogger<EntryPickerViewModel> CreatePickerLogger() => loggerFactory.CreateLogger<EntryPickerViewModel>();

    private void LogReadingStarted(EntryId entry) => ReadingStarted(Logger, LogIdentifier.Fingerprint(entry.Format()));

    private void LogReadingRestarted(EntryId entry) => ReadingRestarted(Logger, LogIdentifier.Fingerprint(entry.Format()));

    private void LogChoiceRequested(EntryId entry)
    {
        if (Logger.IsEnabled(LogLevel.Debug))
        {
            ChoiceRequested(Logger, LogIdentifier.Fingerprint(entry.Format()));
        }
    }

    private void LogPaletteUnavailable(ReaderError error) => PaletteUnavailable(Logger, error.GetType().Name);

    private void LogPaletteLoadFailure(Exception exception) => PaletteLoadFailure(Logger, exception);

    private void LogRollbackFailure(Exception exception) => RollbackFailure(Logger, exception);
}
