using Microsoft.Extensions.Logging;

namespace Gamebook.Infrastructure.Logging;

public sealed partial class ApplicationLogHost
{
    [LoggerMessage(EventId = 1020, Level = LogLevel.Information, Message = "Application starting")]
    private partial void LogStarting();

    [LoggerMessage(EventId = 1021, Level = LogLevel.Information, Message = "Application shutting down")]
    private partial void LogShuttingDown();

    [LoggerMessage(EventId = 1022, Level = LogLevel.Critical, Message = "Application terminated unexpectedly")]
    private partial void LogUnexpectedTermination(Exception exception);

    [LoggerMessage(EventId = 1023, Level = LogLevel.Error, Message = "Unobserved background task failed")]
    private partial void LogUnobservedTaskFailure(Exception exception);

    [LoggerMessage(EventId = 1024, Level = LogLevel.Critical, Message = "Unhandled process exception; terminating: {IsTerminating}")]
    private partial void LogUnhandledException(Exception? exception, bool isTerminating);
}
