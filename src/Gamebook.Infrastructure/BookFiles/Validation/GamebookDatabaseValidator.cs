using Gamebook.Infrastructure.BookFiles.Validation.Errors;
using Gamebook.Infrastructure.Persistence;
using Gamebook.Infrastructure.Persistence.Entities;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Gamebook.Infrastructure.BookFiles.Validation;

public sealed partial class GamebookDatabaseValidator
{
    public static Task<GamebookDatabaseValidationResultBase> ValidateForReader(
        string databasePath,
        CancellationToken cancellationToken = default) =>
        Validate(databasePath, GamebookDatabaseConsumer.Reader, cancellationToken);

    public static Task<GamebookDatabaseValidationResultBase> ValidateForEditor(
        string databasePath,
        CancellationToken cancellationToken = default) =>
        Validate(databasePath, GamebookDatabaseConsumer.Editor, cancellationToken);

    private static Task<GamebookDatabaseValidationResultBase> Validate(
        string databasePath,
        GamebookDatabaseConsumer consumer,
        CancellationToken cancellationToken = default) =>
        ReadExistingAsync<GamebookDatabaseValidationResultBase>(
            databasePath,
            connection => ValidateCurrentAsync(connection, databasePath, consumer, cancellationToken),
            error => new GamebookDatabaseValidationResultBase.Invalid(error),
            cancellationToken);

    private static async Task<GamebookDatabaseValidationResultBase> ValidateCurrentAsync(
        SqliteConnection connection,
        string databasePath,
        GamebookDatabaseConsumer consumer,
        CancellationToken cancellationToken = default)
    {
        await using var context = CreateContext(connection);

        var availableMigrations = context.Database.GetMigrations().ToArray();
        var appliedMigrations = await GetAppliedMigrationsAsync(connection, cancellationToken);
        if (appliedMigrations is null)
        {
            return new GamebookDatabaseValidationResultBase.Invalid(new GamebookDatabaseInvalidSchema(databasePath));
        }

        var unsupportedMigrations = appliedMigrations
            .Except(availableMigrations, StringComparer.Ordinal)
            .OrderBy(migration => migration, StringComparer.Ordinal)
            .ToArray();

        if (unsupportedMigrations.Length > 0)
        {
            return new GamebookDatabaseValidationResultBase.Invalid(
                new GamebookDatabaseSchemaTooNew(unsupportedMigrations));
        }

        var pendingMigrations = availableMigrations
            .Except(appliedMigrations, StringComparer.Ordinal)
            .ToArray();

        if (pendingMigrations.Length > 0)
        {
            return new GamebookDatabaseValidationResultBase.Invalid(
                new GamebookDatabaseMigrationsPending(pendingMigrations));
        }

        if (!await HasExpectedSchemaAsync(connection, cancellationToken))
        {
            return new GamebookDatabaseValidationResultBase.Invalid(
                new GamebookDatabaseInvalidSchema(databasePath));
        }

        if (consumer is GamebookDatabaseConsumer.Reader)
        {
            var readerValidation = await ValidateReaderDataAsync(context, cancellationToken);

            if (readerValidation is not null)
            {
                return new GamebookDatabaseValidationResultBase.Invalid(readerValidation);
            }
        }

        return new GamebookDatabaseValidationResultBase.Valid(databasePath);
    }

    private static GamebookDbContext CreateContext(SqliteConnection connection) =>
        new(new DbContextOptionsBuilder<GamebookDbContext>().UseSqlite(connection).Options);

    private static async Task<IReadOnlyList<string>?> GetAppliedMigrationsAsync(
        SqliteConnection connection,
        CancellationToken cancellationToken = default)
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

            var tableExists = Convert.ToInt64(await tableExistsCommand.ExecuteScalarAsync(cancellationToken)) == 1;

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
            ORDER BY rowid;
            """;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        while (await reader.ReadAsync(cancellationToken))
        {
            if (reader.IsDBNull(0) || reader.GetFieldType(0) != typeof(string))
            {
                return null;
            }

            migrations.Add(reader.GetString(0));
        }

        return migrations;
    }

    private static async Task<bool> HasExpectedSchemaAsync(
        SqliteConnection connection,
        CancellationToken cancellationToken = default)
    {
        foreach (var expectedTable in ExpectedTables)
        {
            var tableSql = await GetTableSqlAsync(connection, expectedTable.Name, cancellationToken);
            if (tableSql is null
                || !await HasExpectedColumnsAsync(connection, expectedTable, cancellationToken)
                || !await HasExpectedForeignKeysAsync(connection, expectedTable, cancellationToken)
                || !await HasExpectedIndexesAsync(connection, expectedTable, cancellationToken)
                || !MatchesFingerprint(tableSql, expectedTable.SchemaSql))
            {
                return false;
            }
        }

        return true;
    }

    private static async Task<string?> GetTableSqlAsync(
        SqliteConnection connection,
        string tableName,
        CancellationToken cancellationToken = default)
    {
        await using var command = connection.CreateCommand();
        command.CommandText =
            """
            SELECT "sql"
            FROM sqlite_master
            WHERE "type" = 'table' AND "name" = $tableName COLLATE BINARY;
            """;
        command.Parameters.AddWithValue("$tableName", tableName);

        var sql = await command.ExecuteScalarAsync(cancellationToken);
        return sql as string;
    }

    private static async Task<bool> HasExpectedColumnsAsync(
        SqliteConnection connection,
        ExpectedTable expectedTable,
        CancellationToken cancellationToken = default)
    {
        var actualColumns = new List<ActualColumn>();
        await using var command = connection.CreateCommand();
        command.CommandText = $"PRAGMA table_info({QuoteIdentifier(expectedTable.Name)});";
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        while (await reader.ReadAsync(cancellationToken))
        {
            actualColumns.Add(new ActualColumn(
                reader.GetString(1),
                reader.GetString(2),
                reader.GetInt64(3) != 0,
                Convert.ToInt32(reader.GetInt64(5))));
        }

        return actualColumns.Count == expectedTable.Columns.Count
            && expectedTable.Columns.All(expected =>
                actualColumns.Any(actual =>
                    actual.Name == expected.Name
                    && actual.Type == expected.Type
                    && actual.IsRequired == expected.IsRequired
                    && actual.PrimaryKeyOrdinal == expected.PrimaryKeyOrdinal));
    }

    private static async Task<bool> HasExpectedForeignKeysAsync(
        SqliteConnection connection,
        ExpectedTable expectedTable,
        CancellationToken cancellationToken = default)
    {
        var rowsByForeignKey = new Dictionary<long, List<ActualForeignKeyColumn>>();
        await using var command = connection.CreateCommand();
        command.CommandText = $"PRAGMA foreign_key_list({QuoteIdentifier(expectedTable.Name)});";
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        while (await reader.ReadAsync(cancellationToken))
        {
            var foreignKeyId = reader.GetInt64(0);
            if (!rowsByForeignKey.TryGetValue(foreignKeyId, out var columns))
            {
                columns = [];
                rowsByForeignKey.Add(foreignKeyId, columns);
            }

            columns.Add(new ActualForeignKeyColumn(
                reader.GetInt64(1),
                reader.GetString(2),
                reader.GetString(3),
                reader.GetString(4),
                reader.GetString(5),
                reader.GetString(6),
                reader.GetString(7)));
        }

        var actualForeignKeys = rowsByForeignKey.Values
            .Select(columns => columns.OrderBy(column => column.Sequence).ToArray())
            .Select(columns => new ActualForeignKey(
                columns[0].PrincipalTable,
                [.. columns.Select(column => column.Column)],
                [.. columns.Select(column => column.PrincipalColumn)],
                columns[0].OnUpdate,
                columns[0].OnDelete,
                columns[0].Match))
            .ToArray();

        return actualForeignKeys.Length == expectedTable.ForeignKeys.Count
            && expectedTable.ForeignKeys.All(expected =>
                actualForeignKeys.Any(actual =>
                    actual.PrincipalTable == expected.PrincipalTable
                    && actual.Columns.SequenceEqual(expected.Columns, StringComparer.Ordinal)
                    && actual.PrincipalColumns.SequenceEqual(expected.PrincipalColumns, StringComparer.Ordinal)
                    && actual.OnUpdate == expected.OnUpdate
                    && actual.OnDelete == expected.OnDelete
                    && actual.Match == expected.Match));
    }

    private static async Task<bool> HasExpectedIndexesAsync(
        SqliteConnection connection,
        ExpectedTable expectedTable,
        CancellationToken cancellationToken = default)
    {
        var actualIndexes = new Dictionary<string, bool>(StringComparer.Ordinal);
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = $"PRAGMA index_list({QuoteIdentifier(expectedTable.Name)});";
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);

            while (await reader.ReadAsync(cancellationToken))
            {
                actualIndexes.Add(reader.GetString(1), reader.GetInt64(2) != 0);
            }
        }

        foreach (var expectedIndex in expectedTable.Indexes)
        {
            if (!actualIndexes.TryGetValue(expectedIndex.Name, out var isUnique)
                || isUnique != expectedIndex.IsUnique
                || !await HasExpectedIndexColumnsAsync(connection, expectedIndex, cancellationToken)
                || !await MatchesExpectedIndexSqlAsync(connection, expectedIndex, cancellationToken))
            {
                return false;
            }
        }

        return true;
    }

    private static async Task<bool> HasExpectedIndexColumnsAsync(
        SqliteConnection connection,
        ExpectedIndex expectedIndex,
        CancellationToken cancellationToken = default)
    {
        var actualColumns = new List<string>();
        await using var command = connection.CreateCommand();
        command.CommandText = $"PRAGMA index_info({QuoteIdentifier(expectedIndex.Name)});";
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        while (await reader.ReadAsync(cancellationToken))
        {
            actualColumns.Add(reader.GetString(2));
        }

        return actualColumns.SequenceEqual(expectedIndex.Columns, StringComparer.Ordinal);
    }

    private static async Task<bool> MatchesExpectedIndexSqlAsync(
        SqliteConnection connection,
        ExpectedIndex expectedIndex,
        CancellationToken cancellationToken = default)
    {
        await using var command = connection.CreateCommand();
        command.CommandText =
            """
            SELECT "sql"
            FROM sqlite_master
            WHERE "type" = 'index' AND "name" = $indexName COLLATE BINARY;
            """;
        command.Parameters.AddWithValue("$indexName", expectedIndex.Name);

        var sql = await command.ExecuteScalarAsync(cancellationToken) as string;
        return sql is not null && MatchesFingerprint(sql, expectedIndex.SchemaSql);
    }

    private static string QuoteIdentifier(string identifier) =>
        $"\"{identifier.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";

    private static bool MatchesFingerprint(string actualSql, string expectedSql) =>
        string.Equals(
            NormalizeSql(actualSql),
            NormalizeSql(expectedSql),
            StringComparison.Ordinal);

    private static string NormalizeSql(string sql) =>
        string.Concat(sql.Where(character => !char.IsWhiteSpace(character))).ToUpperInvariant();

    private static async Task<GamebookDatabaseValidationErrorBase?> ValidateReaderDataAsync(
        GamebookDbContext context,
        CancellationToken cancellationToken = default)
    {
        if (!await context.Entries.AsNoTracking().AnyAsync(cancellationToken))
        {
            return new ReaderDatabaseHasNoEntries();
        }

        var configuration = await context.GamebookConfiguration
            .AsNoTracking()
            .SingleOrDefaultAsync(
                entity => entity.Id == GamebookConfigurationEntity.SingletonId,
                cancellationToken);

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
                    cancellationToken);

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

    private sealed record ActualColumn(
        string Name,
        string Type,
        bool IsRequired,
        int PrimaryKeyOrdinal);

    private sealed record ActualForeignKeyColumn(
        long Sequence,
        string PrincipalTable,
        string Column,
        string PrincipalColumn,
        string OnUpdate,
        string OnDelete,
        string Match);

    private sealed record ActualForeignKey(
        string PrincipalTable,
        IReadOnlyList<string> Columns,
        IReadOnlyList<string> PrincipalColumns,
        string OnUpdate,
        string OnDelete,
        string Match);
}
