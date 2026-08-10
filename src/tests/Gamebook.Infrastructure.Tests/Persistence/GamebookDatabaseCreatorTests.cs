using Gamebook.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using SQLitePCL;

namespace Gamebook.Infrastructure.Tests;

public sealed class GamebookDatabaseCreatorTests
{
    static GamebookDatabaseCreatorTests()
    {
        Batteries_V2.Init();
    }

    [Fact]
    public async Task Create_builds_a_migrated_editor_database_with_configuration_and_no_sample_entries()
    {
        using var directory = new TemporaryDatabaseDirectory(nameof(Create_builds_a_migrated_editor_database_with_configuration_and_no_sample_entries));
        var databasePath = directory.GetPath("new-gamebook.db");

        var result = await new GamebookDatabaseCreator().Create(
            databasePath,
            TestContext.Current.CancellationToken);

        var created = Assert.IsType<GamebookDatabaseCreationResult.Created>(result);
        Assert.Equal(databasePath, created.DatabasePath);
        Assert.True(File.Exists(databasePath));

        var validation = await new GamebookDatabaseValidator().ValidateForEditor(
            databasePath,
            TestContext.Current.CancellationToken);
        Assert.IsType<GamebookDatabaseValidationResult.Valid>(validation);

        await using var context = CreateContext(databasePath);
        Assert.Equal(
            context.Database.GetMigrations(),
            await context.Database.GetAppliedMigrationsAsync(TestContext.Current.CancellationToken));
        Assert.Equal(1, await context.GamebookConfiguration.CountAsync(TestContext.Current.CancellationToken));
        Assert.Equal(0, await context.Entries.CountAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Create_refuses_an_existing_file_without_overwriting_or_migrating_it()
    {
        using var directory = new TemporaryDatabaseDirectory(nameof(Create_refuses_an_existing_file_without_overwriting_or_migrating_it));
        var databasePath = directory.GetPath("existing.db");
        var expectedContents = new byte[] { 0x64, 0x6F, 0x20, 0x6E, 0x6F, 0x74, 0x20, 0x74, 0x6F, 0x75, 0x63, 0x68 };
        await File.WriteAllBytesAsync(databasePath, expectedContents, TestContext.Current.CancellationToken);

        var result = await new GamebookDatabaseCreator().Create(
            databasePath,
            TestContext.Current.CancellationToken);

        var failed = Assert.IsType<GamebookDatabaseCreationResult.Failed>(result);
        Assert.IsType<GamebookDatabaseAlreadyExists>(failed.Error);
        Assert.Equal(expectedContents, await File.ReadAllBytesAsync(databasePath, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Create_removes_its_new_file_when_creation_is_cancelled()
    {
        using var directory = new TemporaryDatabaseDirectory(nameof(Create_removes_its_new_file_when_creation_is_cancelled));
        var databasePath = directory.GetPath("cancelled.db");
        using var cancellationSource = new CancellationTokenSource();
        cancellationSource.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => new GamebookDatabaseCreator().Create(databasePath, cancellationSource.Token));

        Assert.False(File.Exists(databasePath));
    }

    private static GamebookDbContext CreateContext(string databasePath)
    {
        var options = new DbContextOptionsBuilder<GamebookDbContext>()
            .UseSqlite(
                new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder
                {
                    DataSource = databasePath,
                    ForeignKeys = true,
                    Pooling = false
                }.ToString())
            .Options;

        return new GamebookDbContext(options);
    }
}

internal sealed class TemporaryDatabaseDirectory : IDisposable
{
    private readonly string _directoryPath;

    public TemporaryDatabaseDirectory(string testName)
    {
        _directoryPath = Path.Combine(
            AppContext.BaseDirectory,
            testName,
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directoryPath);
    }

    public string GetPath(string fileName) => Path.Combine(_directoryPath, fileName);

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();

        if (Directory.Exists(_directoryPath))
        {
            Directory.Delete(_directoryPath, recursive: true);
        }
    }
}
