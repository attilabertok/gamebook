using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Gamebook.Infrastructure.Persistence;

public sealed partial class DatabaseInitializer(
    IDbContextFactory<GamebookDbContext> dbContextFactory,
    ILogger<DatabaseInitializer>? logger = null)
{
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
