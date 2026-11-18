using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Gamebook.Infrastructure.Persistence;

public sealed partial class DatabaseInitializer
{
    private readonly ILogger<DatabaseInitializer> log = logger ?? NullLogger<DatabaseInitializer>.Instance;

    private Stopwatch BeginMigrationLogging()
    {
        MigrationStarted();
        return Stopwatch.StartNew();
    }

    private void LogMigrationCompleted(Stopwatch clock) => MigrationCompleted(clock.Elapsed.TotalMilliseconds);

    [LoggerMessage(EventId = 5001, Level = LogLevel.Information, Message = "Database migration started")]
    private partial void MigrationStarted();

    [LoggerMessage(EventId = 5002, Level = LogLevel.Information, Message = "Database migration completed in {ElapsedMilliseconds} ms")]
    private partial void MigrationCompleted(double elapsedMilliseconds);
}
