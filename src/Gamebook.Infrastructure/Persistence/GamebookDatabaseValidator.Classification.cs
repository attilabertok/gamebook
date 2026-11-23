using System.Collections.Immutable;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Gamebook.Infrastructure.Persistence;

public sealed partial class GamebookDatabaseValidator
{
    private const int ReadBusyTimeoutSeconds = 1;

    public static Task<GamebookDatabaseClassification> ClassifyForUpgradeAsync(
        string databasePath,
        CancellationToken ct = default) =>
        ReadExistingAsync<GamebookDatabaseClassification>(
            databasePath,
            connection => ClassifyForUpgradeAsync(connection, databasePath, ct),
            error => new GamebookDatabaseClassification.Invalid(error),
            ct);

    internal static async Task<GamebookDatabaseClassification> ClassifyForUpgradeAsync(
        SqliteConnection connection,
        string databasePath,
        CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        await using var context = CreateContext(connection);
        var known = context.Database.GetMigrations().ToImmutableArray();
        var history = await GetAppliedMigrationsAsync(connection, ct);
        if (history is null)
        {
            return new GamebookDatabaseClassification.Invalid(new GamebookDatabaseInvalidSchema(databasePath));
        }

        var applied = history.ToImmutableArray();
        var unknown = applied.Except(known, StringComparer.Ordinal).Order(StringComparer.Ordinal).ToImmutableArray();
        if (!unknown.IsEmpty)
        {
            return new GamebookDatabaseClassification.Invalid(new GamebookDatabaseSchemaTooNew(unknown));
        }

        if (applied.IsEmpty || !applied.SequenceEqual(known.Take(applied.Length), StringComparer.Ordinal))
        {
            return new GamebookDatabaseClassification.Invalid(new GamebookDatabaseInvalidSchema(databasePath));
        }

        if (!await GamebookMigrationSchema.MatchesAsync(connection, applied[^1], ct))
        {
            return new GamebookDatabaseClassification.Invalid(new GamebookDatabaseInvalidSchema(databasePath));
        }

        if (known.Length == applied.Length)
        {
            return new GamebookDatabaseClassification.Current(databasePath);
        }

        await using var lockCheck = connection.CreateCommand();
        lockCheck.CommandText = "SELECT EXISTS (SELECT 1 FROM __EFMigrationsLock)";
        if (Convert.ToInt64(await lockCheck.ExecuteScalarAsync(ct)) != 0)
        {
            return new GamebookDatabaseClassification.Invalid(new GamebookDatabaseInvalidSchema(databasePath));
        }

        return new GamebookDatabaseClassification.Upgradeable(databasePath, applied, known[applied.Length..]);
    }

    internal static Task<GamebookDatabaseValidationResult> ValidateAsync(
        string databasePath,
        GamebookDatabaseConsumer consumer,
        CancellationToken ct) =>
        ReadExistingAsync<GamebookDatabaseValidationResult>(
            databasePath,
            connection => ValidateAsync(connection, databasePath, consumer, ct),
            error => new GamebookDatabaseValidationResult.Invalid(error),
            ct);

    internal static async Task<GamebookDatabaseValidationResult> ValidateAsync(
        SqliteConnection connection,
        string databasePath,
        GamebookDatabaseConsumer consumer,
        CancellationToken ct)
    {
        var classification = await ClassifyForUpgradeAsync(connection, databasePath, ct);
        if (classification is GamebookDatabaseClassification.Invalid invalid)
        {
            return new GamebookDatabaseValidationResult.Invalid(invalid.Error);
        }

        if (classification is GamebookDatabaseClassification.Upgradeable upgradeable)
        {
            return new GamebookDatabaseValidationResult.Invalid(new GamebookDatabaseMigrationsPending(upgradeable.PendingMigrationIds));
        }

        if (consumer == GamebookDatabaseConsumer.Reader)
        {
            await using var context = CreateContext(connection);
            if (await ValidateReaderDataAsync(context, ct) is { } error)
            {
                return new GamebookDatabaseValidationResult.Invalid(error);
            }
        }

        return new GamebookDatabaseValidationResult.Valid(databasePath);
    }

    private static async Task<TResult> ReadExistingAsync<TResult>(
        string databasePath,
        Func<SqliteConnection, Task<TResult>> read,
        Func<GamebookDatabaseValidationError, TResult> invalid,
        CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        ct.ThrowIfCancellationRequested();
        if (!File.Exists(databasePath))
        {
            return invalid(new GamebookDatabaseNotFound(databasePath));
        }

        var settings = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Mode = SqliteOpenMode.ReadOnly,
            Cache = SqliteCacheMode.Private,
            Pooling = false,
            DefaultTimeout = ReadBusyTimeoutSeconds,
        };

        try
        {
            await using var connection = new SqliteConnection(settings.ToString());
            await connection.OpenAsync(ct);
            return await read(connection);
        }
        catch (SqliteException exception) when (IsNotSqlite(exception))
        {
            return invalid(new GamebookDatabaseNotSqlite(databasePath));
        }
        catch (Exception exception) when (IsAccessFailure(exception))
        {
            return invalid(new GamebookDatabaseNotAccessible(databasePath));
        }
        catch (SqliteException)
        {
            return invalid(new GamebookDatabaseInvalidSchema(databasePath));
        }
    }
}
