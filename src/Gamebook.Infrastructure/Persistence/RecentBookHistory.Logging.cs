using Gamebook.Infrastructure.Logging;
using Microsoft.Extensions.Logging;

namespace Gamebook.Infrastructure.Persistence;

public sealed partial class RecentBookHistory
{
    private readonly ILogger historyLogger = logger;

    private static ILogger CreateLogger() => ApplicationLogHost.CreateLogger(typeof(RecentBookHistory).FullName!);

    [LoggerMessage(EventId = 5060, Level = LogLevel.Warning, Message = "Recent books could not be read")]
    private partial void LogReadFailure();

    [LoggerMessage(EventId = 5061, Level = LogLevel.Warning, Message = "Recent books could not be saved after opening a book")]
    private partial void LogWriteFailure();
}
