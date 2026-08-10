using Gamebook.Infrastructure.Persistence;
using Gamebook.Infrastructure.Persistence.Entities;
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
        Assert.Empty(directory.GetFilePaths());
    }

    [Fact]
    public async Task Create_removes_private_temp_artifacts_when_initialization_fails_after_migration()
    {
        using var directory = new TemporaryDatabaseDirectory(nameof(Create_removes_private_temp_artifacts_when_initialization_fails_after_migration));
        var databasePath = directory.GetPath("failed.db");
        var migrationStarted = false;
        var creator = new GamebookDatabaseCreator(
            async (context, ct) =>
            {
                await context.Database.MigrateAsync(ct);
                migrationStarted = true;
                throw new InvalidOperationException("Fail after the SQLite migration.");
            });

        var result = await creator.Create(databasePath, TestContext.Current.CancellationToken);

        var failed = Assert.IsType<GamebookDatabaseCreationResult.Failed>(result);
        Assert.IsType<GamebookDatabaseCreationFailed>(failed.Error);
        Assert.True(migrationStarted);
        Assert.False(File.Exists(databasePath));
        Assert.Empty(directory.GetFilePaths());
    }

    [Fact]
    public async Task Create_refuses_a_destination_taken_over_before_publish()
    {
        using var directory = new TemporaryDatabaseDirectory(nameof(Create_refuses_a_destination_taken_over_before_publish));
        var databasePath = directory.GetPath("taken-over.db");
        var expectedContents = new byte[] { 0x74, 0x61, 0x6B, 0x65, 0x6E, 0x20, 0x6F, 0x76, 0x65, 0x72 };
        var creator = new GamebookDatabaseCreator(
            async (context, ct) =>
            {
                await context.Database.MigrateAsync(ct);
                await File.WriteAllBytesAsync(databasePath, expectedContents, ct);
            });

        var result = await creator.Create(databasePath, TestContext.Current.CancellationToken);

        var failed = Assert.IsType<GamebookDatabaseCreationResult.Failed>(result);
        Assert.IsType<GamebookDatabaseAlreadyExists>(failed.Error);
        Assert.Equal(expectedContents, await File.ReadAllBytesAsync(databasePath, TestContext.Current.CancellationToken));
        Assert.Equal([databasePath], directory.GetFilePaths());
    }

    [Fact]
    public async Task Create_allows_only_one_simultaneous_creator_to_publish()
    {
        using var directory = new TemporaryDatabaseDirectory(nameof(Create_allows_only_one_simultaneous_creator_to_publish));
        var databasePath = directory.GetPath("simultaneous.db");
        var initializedCount = 0;
        var bothInitializationsCompleted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var publish = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var creator = new GamebookDatabaseCreator(
            async (context, ct) =>
            {
                await context.Database.MigrateAsync(ct);
                context.GamebookConfiguration.Add(new GamebookConfigurationEntity());
                await context.SaveChangesAsync(ct);

                if (Interlocked.Increment(ref initializedCount) == 2)
                {
                    bothInitializationsCompleted.TrySetResult();
                }

                await publish.Task.WaitAsync(ct);
            });

        var firstAttempt = creator.Create(databasePath, TestContext.Current.CancellationToken);
        var secondAttempt = creator.Create(databasePath, TestContext.Current.CancellationToken);

        await bothInitializationsCompleted.Task.WaitAsync(TestContext.Current.CancellationToken);
        publish.TrySetResult();
        var results = await Task.WhenAll(firstAttempt, secondAttempt);

        Assert.Single(results.OfType<GamebookDatabaseCreationResult.Created>());
        var failed = Assert.Single(results.OfType<GamebookDatabaseCreationResult.Failed>());
        Assert.IsType<GamebookDatabaseAlreadyExists>(failed.Error);
        Assert.Equal([databasePath], directory.GetFilePaths());

        var validation = await new GamebookDatabaseValidator().ValidateForEditor(
            databasePath,
            TestContext.Current.CancellationToken);
        Assert.IsType<GamebookDatabaseValidationResult.Valid>(validation);
    }

    [Fact]
    public async Task Create_preserves_its_typed_failure_when_private_cleanup_throws()
    {
        using var directory = new TemporaryDatabaseDirectory(nameof(Create_preserves_its_typed_failure_when_private_cleanup_throws));
        var databasePath = directory.GetPath("cleanup-failure.db");
        var creator = new GamebookDatabaseCreator(
            (_, _) => throw new InvalidOperationException("Initialization failed."),
            _ => throw new IOException("Cleanup failed."));

        var result = await creator.Create(databasePath, TestContext.Current.CancellationToken);

        var failed = Assert.IsType<GamebookDatabaseCreationResult.Failed>(result);
        Assert.IsType<GamebookDatabaseCreationFailed>(failed.Error);
        Assert.False(File.Exists(databasePath));
    }

    [Fact]
    public async Task Create_preserves_cancellation_when_private_cleanup_throws()
    {
        using var directory = new TemporaryDatabaseDirectory(nameof(Create_preserves_cancellation_when_private_cleanup_throws));
        var databasePath = directory.GetPath("cancelled-cleanup.db");
        using var cancellationSource = new CancellationTokenSource();
        cancellationSource.Cancel();
        var creator = new GamebookDatabaseCreator(
            (_, _) => throw new InvalidOperationException("Initialization should not run."),
            _ => throw new IOException("Cleanup failed."));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => creator.Create(databasePath, cancellationSource.Token));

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

    public IReadOnlyList<string> GetFilePaths() =>
        Directory.GetFiles(_directoryPath).OrderBy(path => path, StringComparer.Ordinal).ToArray();

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();

        if (Directory.Exists(_directoryPath))
        {
            Directory.Delete(_directoryPath, recursive: true);
        }
    }
}
