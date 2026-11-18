using Gamebook.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Gamebook.UxFixtures;

internal sealed class ProbeDbContextFactory(string path) : IDbContextFactory<GamebookDbContext>
{
    public GamebookDbContext CreateDbContext() =>
        new(new DbContextOptionsBuilder<GamebookDbContext>().UseSqlite($"Data Source={path}").Options);
}
