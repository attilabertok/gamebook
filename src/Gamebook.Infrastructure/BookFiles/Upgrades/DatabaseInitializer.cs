using System.Diagnostics;
using Gamebook.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Gamebook.Infrastructure.BookFiles.Upgrades;

public sealed partial class DatabaseInitializer(
    IDbContextFactory<GamebookDbContext> dbContextFactory,
    ILogger<DatabaseInitializer>? logger = null)
{
    public void Initialize()
    {
        using var scope = log.BeginScope(CreateMigrationContext());
        var started = BeginMigration();
        Migrate();
        MigrationCompleted(Stopwatch.GetElapsedTime(started).TotalMilliseconds);
    }

    public async Task Initialize(CancellationToken cancellationToken)
    {
        using var scope = log.BeginScope(CreateMigrationContext());
        var started = BeginMigration();
        await MigrateAsync(cancellationToken);
        MigrationCompleted(Stopwatch.GetElapsedTime(started).TotalMilliseconds);
    }

    private long BeginMigration()
    {
        MigrationStarted();
        return Stopwatch.GetTimestamp();
    }

    private void Migrate()
    {
        using var context = dbContextFactory.CreateDbContext();
        context.Database.Migrate();
    }

    private async Task MigrateAsync(CancellationToken cancellationToken)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        await context.Database.MigrateAsync(cancellationToken);
    }
}
