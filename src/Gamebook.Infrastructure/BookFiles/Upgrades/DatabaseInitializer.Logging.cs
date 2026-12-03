using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Gamebook.Infrastructure.BookFiles.Upgrades;

public sealed partial class DatabaseInitializer
{
    private readonly ILogger<DatabaseInitializer> log = logger ?? NullLogger<DatabaseInitializer>.Instance;

    private static Dictionary<string, object> CreateMigrationContext() => new()
    {
        ["OperationId"] = (Activity.Current?.TraceId ?? ActivityTraceId.CreateRandom()).ToString(),
    };

    [LoggerMessage(EventId = 5001, Level = LogLevel.Information, Message = "Database migration started")]
    private partial void MigrationStarted();

    [LoggerMessage(EventId = 5002, Level = LogLevel.Information, Message = "Database migration completed in {ElapsedMilliseconds} ms")]
    private partial void MigrationCompleted(double elapsedMilliseconds);
}
