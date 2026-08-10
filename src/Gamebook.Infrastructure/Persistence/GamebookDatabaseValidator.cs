using Gamebook.Infrastructure.Persistence.Entities;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Gamebook.Infrastructure.Persistence;

public sealed class GamebookDatabaseValidator
{
    public Task<GamebookDatabaseValidationResult> ValidateForReader(
        string databasePath,
        CancellationToken ct = default) =>
        Validate(databasePath, GamebookDatabaseConsumer.Reader, ct);

    public Task<GamebookDatabaseValidationResult> ValidateForEditor(
        string databasePath,
        CancellationToken ct = default) =>
        Validate(databasePath, GamebookDatabaseConsumer.Editor, ct);

    private static async Task<GamebookDatabaseValidationResult> Validate(
        string databasePath,
        GamebookDatabaseConsumer consumer,
        CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);

        if (!File.Exists(databasePath))
        {
            return new GamebookDatabaseValidationResult.Invalid(
                new GamebookDatabaseNotFound(databasePath));
        }

        try
        {
            await using var context = CreateContext(databasePath);
            var connection = GetSqliteConnection(context);
            await connection.OpenAsync(ct);

            await EnsureSqliteAsync(connection, ct);

            var availableMigrations = context.Database.GetMigrations().ToArray();
            var appliedMigrations = await GetAppliedMigrationsAsync(connection, ct);
            var unsupportedMigrations = appliedMigrations
                .Except(availableMigrations, StringComparer.Ordinal)
                .OrderBy(migration => migration, StringComparer.Ordinal)
                .ToArray();

            if (unsupportedMigrations.Length > 0)
            {
                return new GamebookDatabaseValidationResult.Invalid(
                    new GamebookDatabaseSchemaTooNew(unsupportedMigrations));
            }

            var pendingMigrations = availableMigrations
                .Except(appliedMigrations, StringComparer.Ordinal)
                .ToArray();

            if (pendingMigrations.Length > 0)
            {
                return new GamebookDatabaseValidationResult.Invalid(
                    new GamebookDatabaseMigrationsPending(pendingMigrations));
            }

            await ValidateMappedSchemaAsync(context, ct);

            if (consumer is GamebookDatabaseConsumer.Reader)
            {
                var readerValidation = await ValidateReaderDataAsync(context, ct);

                if (readerValidation is not null)
                {
                    return new GamebookDatabaseValidationResult.Invalid(readerValidation);
                }
            }

            return new GamebookDatabaseValidationResult.Valid(databasePath);
        }
        catch (SqliteException exception) when (IsNotSqlite(exception))
        {
            return new GamebookDatabaseValidationResult.Invalid(
                new GamebookDatabaseNotSqlite(databasePath));
        }
        catch (Exception exception) when (IsAccessFailure(exception))
        {
            return new GamebookDatabaseValidationResult.Invalid(
                new GamebookDatabaseNotAccessible(databasePath));
        }
        catch (SqliteException)
        {
            return new GamebookDatabaseValidationResult.Invalid(
                new GamebookDatabaseInvalidSchema(databasePath));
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
            DefaultTimeout = 0
        }.ToString();
        var options = new DbContextOptionsBuilder<GamebookDbContext>()
            .UseSqlite(connectionString)
            .Options;

        return new GamebookDbContext(options);
    }

    private static SqliteConnection GetSqliteConnection(GamebookDbContext context) =>
        context.Database.GetDbConnection() as SqliteConnection
        ?? throw new InvalidOperationException("Gamebook database validation requires SQLite.");

    private static async Task EnsureSqliteAsync(SqliteConnection connection, CancellationToken ct)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT sqlite_version();";
        _ = await command.ExecuteScalarAsync(ct);
    }

    private static async Task<IReadOnlyList<string>> GetAppliedMigrationsAsync(
        SqliteConnection connection,
        CancellationToken ct)
    {
        await using (var tableExistsCommand = connection.CreateCommand())
        {
            tableExistsCommand.CommandText =
                """
                SELECT EXISTS (
                    SELECT 1
                    FROM sqlite_master
                    WHERE type = 'table' AND name = '__EFMigrationsHistory'
                );
                """;

            var tableExists = Convert.ToInt64(await tableExistsCommand.ExecuteScalarAsync(ct)) == 1;

            if (!tableExists)
            {
                return [];
            }
        }

        var migrations = new List<string>();
        await using var command = connection.CreateCommand();
        command.CommandText =
            """
            SELECT "MigrationId"
            FROM "__EFMigrationsHistory"
            ORDER BY "MigrationId";
            """;
        await using var reader = await command.ExecuteReaderAsync(ct);

        while (await reader.ReadAsync(ct))
        {
            migrations.Add(reader.GetString(0));
        }

        return migrations;
    }

    private static async Task ValidateMappedSchemaAsync(GamebookDbContext context, CancellationToken ct)
    {
        _ = await context.Entries
            .AsNoTracking()
            .Select(entry => new { entry.Act, entry.Chapter, entry.Scene, entry.Code })
            .Take(1)
            .ToListAsync(ct);

        _ = await context.Paragraphs
            .AsNoTracking()
            .Select(paragraph => new
            {
                paragraph.Act,
                paragraph.Chapter,
                paragraph.Scene,
                paragraph.EntryCode,
                paragraph.Ordinal,
                paragraph.Text
            })
            .Take(1)
            .ToListAsync(ct);

        _ = await context.Choices
            .AsNoTracking()
            .Select(choice => new
            {
                choice.SourceAct,
                choice.SourceChapter,
                choice.SourceScene,
                choice.SourceEntryCode,
                choice.Ordinal,
                choice.Text,
                choice.TargetAct,
                choice.TargetChapter,
                choice.TargetScene,
                choice.TargetEntryCode
            })
            .Take(1)
            .ToListAsync(ct);

        _ = await context.GamebookConfiguration
            .AsNoTracking()
            .Select(configuration => new
            {
                configuration.Id,
                configuration.StartAct,
                configuration.StartChapter,
                configuration.StartScene,
                configuration.StartEntryCode
            })
            .Take(1)
            .ToListAsync(ct);
    }

    private static async Task<GamebookDatabaseValidationError?> ValidateReaderDataAsync(
        GamebookDbContext context,
        CancellationToken ct)
    {
        if (!await context.Entries.AsNoTracking().AnyAsync(ct))
        {
            return new ReaderDatabaseHasNoEntries();
        }

        var configuration = await context.GamebookConfiguration
            .AsNoTracking()
            .SingleOrDefaultAsync(
                entity => entity.Id == GamebookConfigurationEntity.SingletonId,
                ct);

        if (configuration is
            {
                StartAct: { } act,
                StartChapter: { } chapter,
                StartScene: { } scene,
                StartEntryCode: { } code
            })
        {
            var startExists = await context.Entries
                .AsNoTracking()
                .AnyAsync(
                    entry => entry.Act == act
                        && entry.Chapter == chapter
                        && entry.Scene == scene
                        && entry.Code == code,
                    ct);

            return startExists ? null : new ReaderDatabaseStartIsDangling();
        }

        return new ReaderDatabaseStartIsNotConfigured();
    }

    private static bool IsNotSqlite(SqliteException exception) =>
        exception.SqliteErrorCode == 26
        || exception.Message.Contains("file is not a database", StringComparison.OrdinalIgnoreCase);

    private static bool IsAccessFailure(Exception exception) =>
        exception is UnauthorizedAccessException
            or IOException
            or InvalidOperationException
            or SqliteException
            {
                SqliteErrorCode: 5 or 6 or 8 or 14
            };

    private enum GamebookDatabaseConsumer
    {
        Reader,
        Editor
    }
}

public abstract record GamebookDatabaseValidationResult
{
    private GamebookDatabaseValidationResult()
    {
    }

    public sealed record Valid(string DatabasePath) : GamebookDatabaseValidationResult;

    public sealed record Invalid(GamebookDatabaseValidationError Error) : GamebookDatabaseValidationResult;
}

public abstract record GamebookDatabaseValidationError(string Message);

public sealed record GamebookDatabaseNotFound(string DatabasePath)
    : GamebookDatabaseValidationError("The selected database file no longer exists.");

public sealed record GamebookDatabaseNotAccessible(string DatabasePath)
    : GamebookDatabaseValidationError("The selected database cannot be opened for reading and writing.");

public sealed record GamebookDatabaseNotSqlite(string DatabasePath)
    : GamebookDatabaseValidationError("The selected file is not a SQLite database.");

public sealed record GamebookDatabaseMigrationsPending(IReadOnlyList<string> MigrationIds)
    : GamebookDatabaseValidationError("The selected database requires migrations before it can be opened.");

public sealed record GamebookDatabaseSchemaTooNew(IReadOnlyList<string> MigrationIds)
    : GamebookDatabaseValidationError("The selected database was created by a newer version of Gamebook.");

public sealed record GamebookDatabaseInvalidSchema(string DatabasePath)
    : GamebookDatabaseValidationError("The selected database does not have a valid Gamebook schema.");

public sealed record ReaderDatabaseHasNoEntries()
    : GamebookDatabaseValidationError("The selected database has no entries and cannot be opened by Reader.");

public sealed record ReaderDatabaseStartIsNotConfigured()
    : GamebookDatabaseValidationError("The selected database does not have a configured start entry.");

public sealed record ReaderDatabaseStartIsDangling()
    : GamebookDatabaseValidationError("The selected database's configured start entry does not exist.");
