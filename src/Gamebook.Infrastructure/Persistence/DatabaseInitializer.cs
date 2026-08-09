using Microsoft.EntityFrameworkCore;

namespace Gamebook.Infrastructure.Persistence;

public sealed class DatabaseInitializer(IDbContextFactory<GamebookDbContext> dbContextFactory)
{
    private readonly IDbContextFactory<GamebookDbContext> _dbContextFactory = dbContextFactory;

    public void Initialize()
    {
        using var context = _dbContextFactory.CreateDbContext();
        context.Database.Migrate();
    }

    public async Task Initialize(CancellationToken ct)
    {
        await using var context = await _dbContextFactory.CreateDbContextAsync(ct);
        await context.Database.MigrateAsync(ct);
    }
}
