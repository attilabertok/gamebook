using Gamebook.Infrastructure.Persistence.Entities;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Gamebook.Infrastructure.Persistence;

public sealed class GamebookDatabaseCreator
{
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

        var fileWasCreated = false;

        try
        {
            await using (new FileStream(
                databasePath,
                FileMode.CreateNew,
                FileAccess.ReadWrite,
                FileShare.None,
                bufferSize: 1,
                FileOptions.Asynchronous))
            {
                fileWasCreated = true;
            }
        }
        catch (IOException) when (File.Exists(databasePath))
        {
            return new GamebookDatabaseCreationResult.Failed(
                new GamebookDatabaseAlreadyExists(databasePath));
        }
        catch (Exception)
        {
            return new GamebookDatabaseCreationResult.Failed(
                new GamebookDatabaseCreationFailed(databasePath));
        }

        try
        {
            ct.ThrowIfCancellationRequested();

            await using var context = CreateContext(databasePath);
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

            return new GamebookDatabaseCreationResult.Created(databasePath);
        }
        catch (OperationCanceledException)
        {
            DeleteIncompleteDatabase(databasePath, fileWasCreated);
            throw;
        }
        catch (Exception)
        {
            DeleteIncompleteDatabase(databasePath, fileWasCreated);
            return new GamebookDatabaseCreationResult.Failed(
                new GamebookDatabaseCreationFailed(databasePath));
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

    private static void DeleteIncompleteDatabase(string databasePath, bool fileWasCreated)
    {
        if (!fileWasCreated)
        {
            return;
        }

        File.Delete(databasePath);
        File.Delete($"{databasePath}-journal");
        File.Delete($"{databasePath}-shm");
        File.Delete($"{databasePath}-wal");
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
    : GamebookDatabaseCreationError("A database already exists at the selected path. Choose a new name.");

public sealed record GamebookDatabaseCreationFailed(string DatabasePath)
    : GamebookDatabaseCreationError("The new database could not be created.");
