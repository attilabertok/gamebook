using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Gamebook.Infrastructure.Persistence;

public sealed class GamebookDbContextFactory : IDesignTimeDbContextFactory<GamebookDbContext>
{
    public GamebookDbContext CreateDbContext(string[] args)
    {
        var databasePath = Path.Combine(AppContext.BaseDirectory, "Persistence", "gamebook.design.db");
        Directory.CreateDirectory(Path.GetDirectoryName(databasePath)!);

        var optionsBuilder = new DbContextOptionsBuilder<GamebookDbContext>()
            .UseSqlite($"Data Source={databasePath}");

        return new GamebookDbContext(optionsBuilder.Options);
    }
}
