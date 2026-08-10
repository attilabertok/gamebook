using Gamebook.Infrastructure.Persistence.Entities;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Gamebook.Infrastructure.Persistence;

public sealed class GamebookDatabaseCreator
{
    private readonly Func<GamebookDbContext, CancellationToken, Task> initializeDatabaseAsync;
    private readonly Action<string> cleanupPrivateDatabaseArtifacts;

    public GamebookDatabaseCreator()
        : this(InitializeDatabaseAsync, DeletePrivateDatabaseArtifacts)
    {
    }

    internal GamebookDatabaseCreator(
        Func<GamebookDbContext, CancellationToken, Task> initializeDatabaseAsync,
        Action<string>? cleanupPrivateDatabaseArtifacts = null)
    {
        ArgumentNullException.ThrowIfNull(initializeDatabaseAsync);

        this.initializeDatabaseAsync = initializeDatabaseAsync;
        this.cleanupPrivateDatabaseArtifacts =
            cleanupPrivateDatabaseArtifacts ?? DeletePrivateDatabaseArtifacts;
    }

    public async Task<GamebookDatabaseCreationResult> Create(
        string databasePath,
        CancellationToken ct = default)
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
            ct.ThrowIfCancellationRequested();

            await using (var context = CreateContext(privateDatabasePath))
            {
                await initializeDatabaseAsync(context, ct);
            }

            ct.ThrowIfCancellationRequested();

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
            return new GamebookDatabaseCreationResult.Created(databasePath);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception)
        {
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

    private static async Task InitializeDatabaseAsync(GamebookDbContext context, CancellationToken ct)
    {
        await context.Database.MigrateAsync(ct);

        var configuration = await context.GamebookConfiguration
            .SingleOrDefaultAsync(
                entity => entity.Id == GamebookConfigurationEntity.SingletonId,
                ct);

        if (configuration is null)
        {
            context.GamebookConfiguration.Add(new GamebookConfigurationEntity());
            await context.SaveChangesAsync(ct);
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
            Pooling = false
        }.ToString();
        var options = new DbContextOptionsBuilder<GamebookDbContext>()
            .UseSqlite(connectionString)
            .Options;

        return new GamebookDbContext(options);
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

    private static void DeletePrivateDatabaseArtifacts(string privateDatabasePath)
    {
        foreach (var artifactPath in new[]
                 {
                     privateDatabasePath,
                     $"{privateDatabasePath}-journal",
                     $"{privateDatabasePath}-shm",
                     $"{privateDatabasePath}-wal"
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
}

public abstract record GamebookDatabaseCreationResult
{
    private GamebookDatabaseCreationResult()
    {
    }

    public sealed record Created(string DatabasePath) : GamebookDatabaseCreationResult;

    public sealed record Failed(GamebookDatabaseCreationError Error) : GamebookDatabaseCreationResult;
}

public abstract record GamebookDatabaseCreationError(string Message);

public sealed record GamebookDatabaseAlreadyExists(string DatabasePath)
    : GamebookDatabaseCreationError("A database already exists at the selected path. Choose another name.");

public sealed record GamebookDatabaseCreationFailed(string DatabasePath)
    : GamebookDatabaseCreationError("The new database could not be created.");
