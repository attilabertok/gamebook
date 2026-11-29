using Gamebook.Infrastructure.Logging;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Gamebook.Infrastructure.Persistence;

public sealed partial class RecentBookHistory
{
    private readonly ILogger<RecentBookHistory> historyLogger = logger ?? NullLogger<RecentBookHistory>.Instance;

    private static ILogger<RecentBookHistory> CreateLogger() => ApplicationLogHost.CreateLogger<RecentBookHistory>();

    [LoggerMessage(EventId = 5060, Level = LogLevel.Warning, Message = "Recent books could not be read")]
    private partial void LogReadFailure();

    [LoggerMessage(EventId = 5061, Level = LogLevel.Warning, Message = "Recent books could not be saved after opening a book")]
    private partial void LogWriteFailure();
}
