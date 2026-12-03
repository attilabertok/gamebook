using Gamebook.Infrastructure.Persistence.Entities;
using Gamebook.Infrastructure.Persistence.Errors;
using Gamebook.Infrastructure.Persistence.Errors.Creation;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Gamebook.Infrastructure.Persistence;

public sealed partial class GamebookDatabaseCreator
{
    private readonly Func<GamebookDbContext, CancellationToken, Task> initializeDatabaseAsync;
    private readonly Action<string> cleanupPrivateDatabaseArtifacts;

    public GamebookDatabaseCreator(ILogger<GamebookDatabaseCreator>? logger = null)
        : this(InitializeDatabaseAsync, DeletePrivateDatabaseArtifacts, logger)
    {
    }

    internal GamebookDatabaseCreator(
        Func<GamebookDbContext, CancellationToken, Task> initializeDatabaseAsync,
        Action<string>? cleanupPrivateDatabaseArtifacts = null,
        ILogger<GamebookDatabaseCreator>? logger = null)
    {
        ArgumentNullException.ThrowIfNull(initializeDatabaseAsync);

        this.initializeDatabaseAsync = initializeDatabaseAsync;
        this.logger = ResolveLogger(logger);
        this.cleanupPrivateDatabaseArtifacts =
            cleanupPrivateDatabaseArtifacts ?? DeletePrivateDatabaseArtifacts;
    }

    public async Task<GamebookDatabaseCreationResult> Create(
        string databasePath,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);

        if (File.Exists(databasePath))
        {
            return new GamebookDatabaseCreationResult.Failed(
                new GamebookDatabaseAlreadyExists(databasePath));
        }

        string? privateDatabasePath = null;
        var published = false;

        try
        {
            privateDatabasePath = CreatePrivateDatabase(databasePath);
            cancellationToken.ThrowIfCancellationRequested();

            await using (var context = CreateContext(privateDatabasePath))
            {
                await initializeDatabaseAsync(context, cancellationToken);
            }

            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                File.Move(privateDatabasePath, databasePath, overwrite: false);
            }
            catch (IOException) when (File.Exists(databasePath))
            {
                return new GamebookDatabaseCreationResult.Failed(
                    new GamebookDatabaseAlreadyExists(databasePath));
            }

            published = true;
            LogDatabaseCreated(databasePath);
            return new GamebookDatabaseCreationResult.Created(databasePath);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            LogDatabaseCreationFailed(exception);
            return new GamebookDatabaseCreationResult.Failed(
                new GamebookDatabaseCreationFailed(databasePath));
        }
        finally
        {
            if (!published && privateDatabasePath is not null)
            {
                TryDeletePrivateDatabaseArtifacts(privateDatabasePath);
            }
        }
    }

    private static async Task InitializeDatabaseAsync(GamebookDbContext context, CancellationToken cancellationToken = default)
    {
        await context.Database.MigrateAsync(cancellationToken);

        var configuration = await context.GamebookConfiguration
            .SingleOrDefaultAsync(
                entity => entity.Id == GamebookConfigurationEntity.SingletonId,
                cancellationToken);

        if (configuration is null)
        {
            context.GamebookConfiguration.Add(new GamebookConfigurationEntity());
            await context.SaveChangesAsync(cancellationToken);
        }
    }

    private static string CreatePrivateDatabase(string databasePath)
    {
        var destinationPath = Path.GetFullPath(databasePath);
        var directoryPath = Path.GetDirectoryName(destinationPath)!;

        while (true)
        {
            var privateDatabasePath = Path.Combine(
                directoryPath,
                $".{Guid.NewGuid():N}.tmp");

            try
            {
                using (new FileStream(
                           privateDatabasePath,
                           FileMode.CreateNew,
                           FileAccess.ReadWrite,
                           FileShare.None,
                           bufferSize: 1,
                           FileOptions.Asynchronous))
                {
                }

                return privateDatabasePath;
            }
            catch (IOException) when (File.Exists(privateDatabasePath))
            {
            }
        }
    }

    private static GamebookDbContext CreateContext(string databasePath)
    {
        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Mode = SqliteOpenMode.ReadWrite,
            ForeignKeys = true,
            Pooling = false,
        }.ToString();
        var options = new DbContextOptionsBuilder<GamebookDbContext>()
            .UseSqlite(connectionString)
            .Options;

        return new GamebookDbContext(options);
    }

    private static void DeletePrivateDatabaseArtifacts(string privateDatabasePath)
    {
        foreach (var artifactPath in new[]
                 {
                     privateDatabasePath,
                     $"{privateDatabasePath}-journal",
                     $"{privateDatabasePath}-shm",
                     $"{privateDatabasePath}-wal",
                 })
        {
            try
            {
                File.Delete(artifactPath);
            }
            catch
            {
            }
        }
    }

    private void TryDeletePrivateDatabaseArtifacts(string privateDatabasePath)
    {
        try
        {
            cleanupPrivateDatabaseArtifacts(privateDatabasePath);
        }
        catch
        {
        }
    }
}
