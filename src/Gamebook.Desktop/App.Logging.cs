using GameBook.Common.Logging;
using Gamebook.Infrastructure.Logging;
using Gamebook.UI.Operations;
using Microsoft.Extensions.Logging;

namespace Gamebook.Desktop;

public partial class App
{
    private readonly ILogger applicationLogger = ApplicationLogHost.CreateLogger("Gamebook.Desktop.App");

    private static InvalidOperationException DescribeStartupFailure(InvalidOperationException exception) =>
        OperationFailureLogging.MarkExpected(exception, "StartupServicesFailed");

    private void LogBookActivated(string databasePath) => BookActivated(LogIdentifier.Fingerprint(Path.GetFullPath(databasePath)));

    [LoggerMessage(EventId = 1001, Level = LogLevel.Information, Message = "Application window ready")]
    private partial void LogWindowReady();

    [LoggerMessage(EventId = 1002, Level = LogLevel.Information, Message = "Book activated: {BookId}")]
    private partial void BookActivated(string bookId);

    [LoggerMessage(EventId = 1003, Level = LogLevel.Error, Message = "Application resources could not be released during shutdown")]
    private partial void LogShutdownFailure(Exception exception);
}
