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

            if (!await HasExpectedSchemaAsync(connection, ct))
            {
                return new GamebookDatabaseValidationResult.Invalid(
                    new GamebookDatabaseInvalidSchema(databasePath));
            }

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

    private static async Task<bool> HasExpectedSchemaAsync(
        SqliteConnection connection,
        CancellationToken ct)
    {
        foreach (var expectedTable in ExpectedTables)
        {
            var tableSql = await GetTableSqlAsync(connection, expectedTable.Name, ct);
            if (tableSql is null
                || !await HasExpectedColumnsAsync(connection, expectedTable, ct)
                || !await HasExpectedForeignKeysAsync(connection, expectedTable, ct)
                || !await HasExpectedIndexesAsync(connection, expectedTable, ct)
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
        CancellationToken ct)
    {
        await using var command = connection.CreateCommand();
        command.CommandText =
            """
            SELECT "sql"
            FROM sqlite_master
            WHERE "type" = 'table' AND "name" = $tableName COLLATE BINARY;
            """;
        command.Parameters.AddWithValue("$tableName", tableName);

        var sql = await command.ExecuteScalarAsync(ct);
        return sql as string;
    }

    private static async Task<bool> HasExpectedColumnsAsync(
        SqliteConnection connection,
        ExpectedTable expectedTable,
        CancellationToken ct)
    {
        var actualColumns = new List<ActualColumn>();
        await using var command = connection.CreateCommand();
        command.CommandText = $"PRAGMA table_info({QuoteIdentifier(expectedTable.Name)});";
        await using var reader = await command.ExecuteReaderAsync(ct);

        while (await reader.ReadAsync(ct))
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
        CancellationToken ct)
    {
        var rowsByForeignKey = new Dictionary<long, List<ActualForeignKeyColumn>>();
        await using var command = connection.CreateCommand();
        command.CommandText = $"PRAGMA foreign_key_list({QuoteIdentifier(expectedTable.Name)});";
        await using var reader = await command.ExecuteReaderAsync(ct);

        while (await reader.ReadAsync(ct))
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
                columns.Select(column => column.Column).ToArray(),
                columns.Select(column => column.PrincipalColumn).ToArray(),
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
        CancellationToken ct)
    {
        var actualIndexes = new Dictionary<string, bool>(StringComparer.Ordinal);
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = $"PRAGMA index_list({QuoteIdentifier(expectedTable.Name)});";
            await using var reader = await command.ExecuteReaderAsync(ct);

            while (await reader.ReadAsync(ct))
            {
                actualIndexes.Add(reader.GetString(1), reader.GetInt64(2) != 0);
            }
        }

        foreach (var expectedIndex in expectedTable.Indexes)
        {
            if (!actualIndexes.TryGetValue(expectedIndex.Name, out var isUnique)
                || isUnique != expectedIndex.IsUnique
                || !await HasExpectedIndexColumnsAsync(connection, expectedIndex, ct)
                || !await MatchesExpectedIndexSqlAsync(connection, expectedIndex, ct))
            {
                return false;
            }
        }

        return true;
    }

    private static async Task<bool> HasExpectedIndexColumnsAsync(
        SqliteConnection connection,
        ExpectedIndex expectedIndex,
        CancellationToken ct)
    {
        var actualColumns = new List<string>();
        await using var command = connection.CreateCommand();
        command.CommandText = $"PRAGMA index_info({QuoteIdentifier(expectedIndex.Name)});";
        await using var reader = await command.ExecuteReaderAsync(ct);

        while (await reader.ReadAsync(ct))
        {
            actualColumns.Add(reader.GetString(2));
        }

        return actualColumns.SequenceEqual(expectedIndex.Columns, StringComparer.Ordinal);
    }

    private static async Task<bool> MatchesExpectedIndexSqlAsync(
        SqliteConnection connection,
        ExpectedIndex expectedIndex,
        CancellationToken ct)
    {
        await using var command = connection.CreateCommand();
        command.CommandText =
            """
            SELECT "sql"
            FROM sqlite_master
            WHERE "type" = 'index' AND "name" = $indexName COLLATE BINARY;
            """;
        command.Parameters.AddWithValue("$indexName", expectedIndex.Name);

        var sql = await command.ExecuteScalarAsync(ct) as string;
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

    private static readonly IReadOnlyList<ExpectedTable> ExpectedTables =
    [
        new(
            "__EFMigrationsHistory",
            [
                new("MigrationId", "TEXT", true, 1),
                new("ProductVersion", "TEXT", true, 0)
            ],
            [],
            [],
            """
            CREATE TABLE "__EFMigrationsHistory" (
                "MigrationId" TEXT NOT NULL CONSTRAINT "PK___EFMigrationsHistory" PRIMARY KEY,
                "ProductVersion" TEXT NOT NULL
            )
            """),
        new(
            "Entries",
            [
                new("Act", "TEXT", true, 1),
                new("Chapter", "TEXT", true, 2),
                new("Scene", "TEXT", true, 3),
                new("Code", "TEXT", true, 4)
            ],
            [],
            [],
            """
            CREATE TABLE "Entries" (
                "Act" TEXT NOT NULL,
                "Chapter" TEXT NOT NULL,
                "Scene" TEXT NOT NULL,
                "Code" TEXT NOT NULL,
                CONSTRAINT "PK_Entries" PRIMARY KEY ("Act", "Chapter", "Scene", "Code")
            )
            """),
        new(
            "Paragraphs",
            [
                new("Act", "TEXT", true, 1),
                new("Chapter", "TEXT", true, 2),
                new("Scene", "TEXT", true, 3),
                new("EntryCode", "TEXT", true, 4),
                new("Ordinal", "INTEGER", true, 5),
                new("Text", "TEXT", true, 0)
            ],
            [
                new(
                    "Entries",
                    ["Act", "Chapter", "Scene", "EntryCode"],
                    ["Act", "Chapter", "Scene", "Code"],
                    "NO ACTION",
                    "CASCADE",
                    "NONE")
            ],
            [],
            """
            CREATE TABLE "Paragraphs" (
                "Act" TEXT NOT NULL,
                "Chapter" TEXT NOT NULL,
                "Scene" TEXT NOT NULL,
                "EntryCode" TEXT NOT NULL,
                "Ordinal" INTEGER NOT NULL,
                "Text" TEXT NOT NULL,
                CONSTRAINT "PK_Paragraphs" PRIMARY KEY ("Act", "Chapter", "Scene", "EntryCode", "Ordinal"),
                CONSTRAINT "FK_Paragraphs_Entries_Act_Chapter_Scene_EntryCode" FOREIGN KEY ("Act", "Chapter", "Scene", "EntryCode") REFERENCES "Entries" ("Act", "Chapter", "Scene", "Code") ON DELETE CASCADE
            )
            """),
        new(
            "Choices",
            [
                new("SourceAct", "TEXT", true, 1),
                new("SourceChapter", "TEXT", true, 2),
                new("SourceScene", "TEXT", true, 3),
                new("SourceEntryCode", "TEXT", true, 4),
                new("Ordinal", "INTEGER", true, 5),
                new("Text", "TEXT", true, 0),
                new("TargetAct", "TEXT", true, 0),
                new("TargetChapter", "TEXT", true, 0),
                new("TargetScene", "TEXT", true, 0),
                new("TargetEntryCode", "TEXT", true, 0)
            ],
            [
                new(
                    "Entries",
                    ["SourceAct", "SourceChapter", "SourceScene", "SourceEntryCode"],
                    ["Act", "Chapter", "Scene", "Code"],
                    "NO ACTION",
                    "CASCADE",
                    "NONE"),
                new(
                    "Entries",
                    ["TargetAct", "TargetChapter", "TargetScene", "TargetEntryCode"],
                    ["Act", "Chapter", "Scene", "Code"],
                    "NO ACTION",
                    "RESTRICT",
                    "NONE")
            ],
            [
                new(
                    "IX_Choices_TargetAct_TargetChapter_TargetScene_TargetEntryCode",
                    false,
                    ["TargetAct", "TargetChapter", "TargetScene", "TargetEntryCode"],
                    """CREATE INDEX "IX_Choices_TargetAct_TargetChapter_TargetScene_TargetEntryCode" ON "Choices" ("TargetAct", "TargetChapter", "TargetScene", "TargetEntryCode")""")
            ],
            """
            CREATE TABLE "Choices" (
                "SourceAct" TEXT NOT NULL,
                "SourceChapter" TEXT NOT NULL,
                "SourceScene" TEXT NOT NULL,
                "SourceEntryCode" TEXT NOT NULL,
                "Ordinal" INTEGER NOT NULL,
                "Text" TEXT NOT NULL,
                "TargetAct" TEXT NOT NULL,
                "TargetChapter" TEXT NOT NULL,
                "TargetScene" TEXT NOT NULL,
                "TargetEntryCode" TEXT NOT NULL,
                CONSTRAINT "PK_Choices" PRIMARY KEY ("SourceAct", "SourceChapter", "SourceScene", "SourceEntryCode", "Ordinal"),
                CONSTRAINT "FK_Choices_Entries_SourceAct_SourceChapter_SourceScene_SourceEntryCode" FOREIGN KEY ("SourceAct", "SourceChapter", "SourceScene", "SourceEntryCode") REFERENCES "Entries" ("Act", "Chapter", "Scene", "Code") ON DELETE CASCADE,
                CONSTRAINT "FK_Choices_Entries_TargetAct_TargetChapter_TargetScene_TargetEntryCode" FOREIGN KEY ("TargetAct", "TargetChapter", "TargetScene", "TargetEntryCode") REFERENCES "Entries" ("Act", "Chapter", "Scene", "Code") ON DELETE RESTRICT
            )
            """),
        new(
            "GamebookConfiguration",
            [
                new("Id", "INTEGER", true, 1),
                new("StartAct", "TEXT", false, 0),
                new("StartChapter", "TEXT", false, 0),
                new("StartScene", "TEXT", false, 0),
                new("StartEntryCode", "TEXT", false, 0)
            ],
            [
                new(
                    "Entries",
                    ["StartAct", "StartChapter", "StartScene", "StartEntryCode"],
                    ["Act", "Chapter", "Scene", "Code"],
                    "NO ACTION",
                    "NO ACTION",
                    "NONE")
            ],
            [
                new(
                    "IX_GamebookConfiguration_StartAct_StartChapter_StartScene_StartEntryCode",
                    false,
                    ["StartAct", "StartChapter", "StartScene", "StartEntryCode"],
                    """CREATE INDEX "IX_GamebookConfiguration_StartAct_StartChapter_StartScene_StartEntryCode" ON "GamebookConfiguration" ("StartAct", "StartChapter", "StartScene", "StartEntryCode")""")
            ],
            """
            CREATE TABLE "GamebookConfiguration" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_GamebookConfiguration" PRIMARY KEY,
                "StartAct" TEXT NULL,
                "StartChapter" TEXT NULL,
                "StartEntryCode" TEXT NULL,
                "StartScene" TEXT NULL,
                CONSTRAINT "CK_GamebookConfiguration_Singleton" CHECK ("Id" = 1),
                CONSTRAINT "CK_GamebookConfiguration_StartEntry" CHECK (("StartAct" IS NULL AND "StartChapter" IS NULL AND "StartScene" IS NULL AND "StartEntryCode" IS NULL) OR ("StartAct" IS NOT NULL AND "StartChapter" IS NOT NULL AND "StartScene" IS NOT NULL AND "StartEntryCode" IS NOT NULL)),
                CONSTRAINT "FK_GamebookConfiguration_Entries_StartAct_StartChapter_StartScene_StartEntryCode" FOREIGN KEY ("StartAct", "StartChapter", "StartScene", "StartEntryCode") REFERENCES "Entries" ("Act", "Chapter", "Scene", "Code")
            )
            """)
    ];

    private sealed record ExpectedTable(
        string Name,
        IReadOnlyList<ExpectedColumn> Columns,
        IReadOnlyList<ExpectedForeignKey> ForeignKeys,
        IReadOnlyList<ExpectedIndex> Indexes,
        string SchemaSql);

    private sealed record ExpectedColumn(
        string Name,
        string Type,
        bool IsRequired,
        int PrimaryKeyOrdinal);

    private sealed record ActualColumn(
        string Name,
        string Type,
        bool IsRequired,
        int PrimaryKeyOrdinal);

    private sealed record ExpectedForeignKey(
        string PrincipalTable,
        IReadOnlyList<string> Columns,
        IReadOnlyList<string> PrincipalColumns,
        string OnUpdate,
        string OnDelete,
        string Match);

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

    private sealed record ExpectedIndex(
        string Name,
        bool IsUnique,
        IReadOnlyList<string> Columns,
        string SchemaSql);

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
