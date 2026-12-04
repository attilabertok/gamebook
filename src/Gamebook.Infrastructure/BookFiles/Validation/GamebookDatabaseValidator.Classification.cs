using System.Collections.Immutable;
using Gamebook.Infrastructure.BookFiles.Validation.Errors;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Gamebook.Infrastructure.BookFiles.Validation;

public sealed partial class GamebookDatabaseValidator
{
    private const int ReadBusyTimeoutSeconds = 1;

    public static Task<GamebookDatabaseClassificationBase> ClassifyForUpgradeAsync(
        string databasePath,
        CancellationToken cancellationToken = default) =>
        ReadExistingAsync<GamebookDatabaseClassificationBase>(
            databasePath,
            connection => ClassifyForUpgradeAsync(connection, databasePath, cancellationToken),
            error => new GamebookDatabaseClassificationBase.Invalid(error),
            cancellationToken);

    internal static async Task<GamebookDatabaseClassificationBase> ClassifyForUpgradeAsync(
        SqliteConnection connection,
        string databasePath,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using var context = CreateContext(connection);
        var known = context.Database.GetMigrations().ToImmutableArray();
        var history = await GetAppliedMigrationsAsync(connection, cancellationToken);
        if (history is null)
        {
            return new GamebookDatabaseClassificationBase.Invalid(new GamebookDatabaseInvalidSchema(databasePath));
        }

        var applied = history.ToImmutableArray();
        var unknown = applied.Except(known, StringComparer.Ordinal).Order(StringComparer.Ordinal).ToImmutableArray();
        if (!unknown.IsEmpty)
        {
            return new GamebookDatabaseClassificationBase.Invalid(new GamebookDatabaseSchemaTooNew(unknown));
        }

        if (applied.IsEmpty || !applied.SequenceEqual(known.Take(applied.Length), StringComparer.Ordinal))
        {
            return new GamebookDatabaseClassificationBase.Invalid(new GamebookDatabaseInvalidSchema(databasePath));
        }

        if (!await GamebookMigrationSchema.MatchesAsync(connection, applied[^1], cancellationToken))
        {
            return new GamebookDatabaseClassificationBase.Invalid(new GamebookDatabaseInvalidSchema(databasePath));
        }

        if (known.Length == applied.Length)
        {
            return new GamebookDatabaseClassificationBase.Current(databasePath);
        }

        await using var lockCheck = connection.CreateCommand();
        lockCheck.CommandText = "SELECT EXISTS (SELECT 1 FROM __EFMigrationsLock)";
        if (Convert.ToInt64(await lockCheck.ExecuteScalarAsync(cancellationToken)) != 0)
        {
            return new GamebookDatabaseClassificationBase.Invalid(new GamebookDatabaseInvalidSchema(databasePath));
        }

        return new GamebookDatabaseClassificationBase.Upgradeable(databasePath, applied, known[applied.Length..]);
    }

    internal static Task<GamebookDatabaseValidationResultBase> ValidateAsync(
        string databasePath,
        GamebookDatabaseConsumer consumer,
        CancellationToken cancellationToken = default) =>
        ReadExistingAsync<GamebookDatabaseValidationResultBase>(
            databasePath,
            connection => ValidateAsync(connection, databasePath, consumer, cancellationToken),
            error => new GamebookDatabaseValidationResultBase.Invalid(error),
            cancellationToken);

    internal static async Task<GamebookDatabaseValidationResultBase> ValidateAsync(
        SqliteConnection connection,
        string databasePath,
        GamebookDatabaseConsumer consumer,
        CancellationToken cancellationToken = default)
    {
        var classification = await ClassifyForUpgradeAsync(connection, databasePath, cancellationToken);
        if (classification is GamebookDatabaseClassificationBase.Invalid invalid)
        {
            return new GamebookDatabaseValidationResultBase.Invalid(invalid.Error);
        }

        if (classification is GamebookDatabaseClassificationBase.Upgradeable upgradeable)
        {
            return new GamebookDatabaseValidationResultBase.Invalid(new GamebookDatabaseMigrationsPending(upgradeable.PendingMigrationIds));
        }

        if (consumer == GamebookDatabaseConsumer.Reader)
        {
            await using var context = CreateContext(connection);
            if (await ValidateReaderDataAsync(context, cancellationToken) is { } error)
            {
                return new GamebookDatabaseValidationResultBase.Invalid(error);
            }
        }

        return new GamebookDatabaseValidationResultBase.Valid(databasePath);
    }

    private static async Task<TResult> ReadExistingAsync<TResult>(
        string databasePath,
        Func<SqliteConnection, Task<TResult>> read,
        Func<GamebookDatabaseValidationErrorBase, TResult> invalid,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        cancellationToken.ThrowIfCancellationRequested();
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
            await connection.OpenAsync(cancellationToken);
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
