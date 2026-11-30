using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Gamebook.Infrastructure.Persistence;

public sealed partial class DatabaseInitializer
{
    private readonly ILogger<DatabaseInitializer> log = logger ?? NullLogger<DatabaseInitializer>.Instance;

    public void Initialize()
    {
        using var scope = log.BeginScope(CreateMigrationContext());
        var started = BeginMigration();
        Migrate();
        MigrationCompleted(Stopwatch.GetElapsedTime(started).TotalMilliseconds);
    }

    public async Task Initialize(CancellationToken cancellationToken = default)
    {
        using var scope = log.BeginScope(CreateMigrationContext());
        var started = BeginMigration();
        await MigrateAsync(cancellationToken);
        MigrationCompleted(Stopwatch.GetElapsedTime(started).TotalMilliseconds);
    }

    private static Dictionary<string, object> CreateMigrationContext() => new()
    {
        ["OperationId"] = (Activity.Current?.TraceId ?? ActivityTraceId.CreateRandom()).ToString(),
    };

    private long BeginMigration()
    {
        MigrationStarted();
        return Stopwatch.GetTimestamp();
    }

    [LoggerMessage(EventId = 5001, Level = LogLevel.Information, Message = "Database migration started")]
    private partial void MigrationStarted();

    [LoggerMessage(EventId = 5002, Level = LogLevel.Information, Message = "Database migration completed in {ElapsedMilliseconds} ms")]
    private partial void MigrationCompleted(double elapsedMilliseconds);
}
