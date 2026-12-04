using Gamebook.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SQLitePCL;

namespace Gamebook.Infrastructure.Tests.Component.Persistence;

internal sealed class SqliteTestDatabase : IDisposable
{
    private readonly string databaseDirectory;
    private readonly DbContextOptions<GamebookDbContext> options;

    static SqliteTestDatabase()
    {
        Batteries_V2.Init();
    }

    public SqliteTestDatabase(string testName)
    {
        databaseDirectory = Path.Combine(
            AppContext.BaseDirectory,
            testName,
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(databaseDirectory);

        DatabasePath = Path.Combine(databaseDirectory, "gamebook.db");
        ConnectionString = new SqliteConnectionStringBuilder
        {
            DataSource = DatabasePath,
            ForeignKeys = true,
            Pooling = false,
        }.ToString();

        options = new DbContextOptionsBuilder<GamebookDbContext>()
            .UseSqlite(ConnectionString)
            .Options;
    }

    public string ConnectionString { get; }

    public string DatabasePath { get; }

    public SqliteConnection CreateConnection() => new(ConnectionString);

    public IDbContextFactory<GamebookDbContext> CreateFactory() => new TestDbContextFactory(options);

    public GamebookDbContext CreateContext() => new(options);

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();

        if (Directory.Exists(databaseDirectory))
        {
            Directory.Delete(databaseDirectory, recursive: true);
        }
    }
}
