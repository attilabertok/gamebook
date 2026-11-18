using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Gamebook.Infrastructure.Persistence;

public sealed class DatabaseInitializer(
    IDbContextFactory<GamebookDbContext> dbContextFactory,
    ILogger<DatabaseInitializer>? logger = null)
{
    ILogger<DatabaseInitializer> log = logger ?? NullLogger<DatabaseInitializer>.Instance;

    public void Initialize()
    {
        log.LogInformation("Initializing database");
        using var context = dbContextFactory.CreateDbContext();
        log.LogInformation("Starting migration");
        context.Database.Migrate();
        log.LogInformation("Database migration completed");
    }

    public async Task Initialize(CancellationToken ct)
    {
        log.LogInformation("Initializing database asynchronously");
        await using var context = await dbContextFactory.CreateDbContextAsync(ct);
        log.LogInformation("Starting asynchronous migration");
        await context.Database.MigrateAsync(ct);
        log.LogInformation("Asynchronous database migration completed");
    }
}
