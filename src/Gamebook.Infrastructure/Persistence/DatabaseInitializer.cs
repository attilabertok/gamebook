using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Gamebook.Infrastructure.Persistence;

public sealed partial class DatabaseInitializer(
    IDbContextFactory<GamebookDbContext> dbContextFactory,
    ILogger<DatabaseInitializer>? logger = null)
{
    public void Initialize()
    {
        var logging = BeginMigrationLogging();
        using var context = dbContextFactory.CreateDbContext();
        context.Database.Migrate();
        LogMigrationCompleted(logging);
    }

    public async Task Initialize(CancellationToken cancellationToken = default)
    {
        var logging = BeginMigrationLogging();
        await using var context = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        await context.Database.MigrateAsync(cancellationToken);
        LogMigrationCompleted(logging);
    }
}
