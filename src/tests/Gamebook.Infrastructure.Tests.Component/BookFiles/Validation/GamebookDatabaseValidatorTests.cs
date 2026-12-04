using FluentAssertions;
using Gamebook.Infrastructure.BookFiles.Validation;
using Gamebook.Infrastructure.BookFiles.Validation.Errors;
using Gamebook.Infrastructure.Persistence.Entities;
using Gamebook.Infrastructure.Tests.Component.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SQLitePCL;

namespace Gamebook.Infrastructure.Tests.Component.BookFiles.Validation;

public sealed partial class GamebookDatabaseValidatorTests
{
    static GamebookDatabaseValidatorTests()
    {
        Batteries_V2.Init();
    }

    public enum SchemaDefect
    {
        EntriesView,
        MissingParagraphForeignKey,
        MissingConfigurationPrimaryKey,
        MissingSingletonCheck,
        CommentedSingletonCheck,
        PartialChoiceIndex,
    }

    private enum ForeignKeyEnforcement
    {
        Enabled,
        Disabled,
    }

    [Fact]
    public async Task ValidateForReader_accepts_a_writable_current_schema_database_with_a_configured_entry()
    {
        using var database = new SqliteTestDatabase(nameof(ValidateForReader_accepts_a_writable_current_schema_database_with_a_configured_entry));
        await MigrateWithStartEntry(database);

        var result = await GamebookDatabaseValidator.ValidateForReader(
            database.DatabasePath,
            TestContext.Current.CancellationToken);

        result.Should().BeOfType<GamebookDatabaseValidationResultBase.Valid>();
    }

    [Fact]
    public async Task ValidateForEditor_rejects_an_existing_database_that_cannot_be_opened_for_read_write_access()
    {
        using var database = new SqliteTestDatabase(nameof(ValidateForEditor_rejects_an_existing_database_that_cannot_be_opened_for_read_write_access));
        await MigrateWithStartEntry(database);

        await using var lockStream = new FileStream(
            database.DatabasePath,
            FileMode.Open,
            FileAccess.ReadWrite,
            FileShare.None);

        var result = await GamebookDatabaseValidator.ValidateForEditor(
            database.DatabasePath,
            TestContext.Current.CancellationToken);

        var invalid = result.Should().BeOfType<GamebookDatabaseValidationResultBase.Invalid>().Which;
        invalid.Error.Should().BeOfType<GamebookDatabaseNotAccessible>();
    }

    [Fact]
    public async Task ValidateForEditor_rejects_a_non_sqlite_file_without_changing_it()
    {
        using var directory = new TemporaryDatabaseDirectory(nameof(ValidateForEditor_rejects_a_non_sqlite_file_without_changing_it));
        var databasePath = directory.GetPath("not-a-database.db");
        var expectedContents = "Gamebook"u8.ToArray();
        await File.WriteAllBytesAsync(databasePath, expectedContents, TestContext.Current.CancellationToken);

        var result = await GamebookDatabaseValidator.ValidateForEditor(
            databasePath,
            TestContext.Current.CancellationToken);

        var invalid = result.Should().BeOfType<GamebookDatabaseValidationResultBase.Invalid>().Which;
        invalid.Error.Should().BeOfType<GamebookDatabaseNotSqlite>();
        (await File.ReadAllBytesAsync(databasePath, TestContext.Current.CancellationToken)).Should().Equal(expectedContents);
    }

    [Fact]
    public async Task ValidateForEditor_rejects_pending_migrations_without_migrating_the_existing_database()
    {
        using var database = new SqliteTestDatabase(nameof(ValidateForEditor_rejects_pending_migrations_without_migrating_the_existing_database));
        await MigrateWithStartEntry(database);
        var migrations = await RemoveLastAppliedMigration(database.DatabasePath);
        var contentsBeforeValidation = await File.ReadAllBytesAsync(
            database.DatabasePath,
            TestContext.Current.CancellationToken);

        var result = await GamebookDatabaseValidator.ValidateForEditor(
            database.DatabasePath,
            TestContext.Current.CancellationToken);

        var invalid = result.Should().BeOfType<GamebookDatabaseValidationResultBase.Invalid>().Which;
        var pending = invalid.Error.Should().BeOfType<GamebookDatabaseMigrationsPending>().Which;
        pending.MigrationIds.Should().Equal([migrations.Last()]);
        (await File.ReadAllBytesAsync(database.DatabasePath, TestContext.Current.CancellationToken)).Should().Equal(contentsBeforeValidation);
    }

    [Fact]
    public async Task ValidateForEditor_rejects_an_unmigrated_sqlite_database_as_having_pending_migrations()
    {
        using var directory = new TemporaryDatabaseDirectory(nameof(ValidateForEditor_rejects_an_unmigrated_sqlite_database_as_having_pending_migrations));
        var databasePath = directory.GetPath("unmigrated.db");
        await using (var connection = CreateConnection(databasePath))
        {
            await connection.OpenAsync(TestContext.Current.CancellationToken);
        }

        var result = await GamebookDatabaseValidator.ValidateForEditor(
            databasePath,
            TestContext.Current.CancellationToken);

        var invalid = result.Should().BeOfType<GamebookDatabaseValidationResultBase.Invalid>().Which;
        invalid.Error.Should().BeOfType<GamebookDatabaseMigrationsPending>();
    }

    [Fact]
    public async Task ValidateForEditor_rejects_a_database_from_a_newer_schema()
    {
        using var database = new SqliteTestDatabase(nameof(ValidateForEditor_rejects_a_database_from_a_newer_schema));
        await MigrateWithStartEntry(database);
        const string newerMigration = "99999999999999_FromTheFuture";

        await ExecuteAsync(
            database.DatabasePath,
            "INSERT INTO \"__EFMigrationsHistory\" (\"MigrationId\", \"ProductVersion\") VALUES ($migrationId, '10.0.0')",
            ("$migrationId", Value: newerMigration));

        var result = await GamebookDatabaseValidator.ValidateForEditor(
            database.DatabasePath,
            TestContext.Current.CancellationToken);

        var invalid = result.Should().BeOfType<GamebookDatabaseValidationResultBase.Invalid>().Which;
        var tooNew = invalid.Error.Should().BeOfType<GamebookDatabaseSchemaTooNew>().Which;
        tooNew.MigrationIds.Should().Equal([newerMigration]);
    }

    [Fact]
    public async Task ValidateForEditor_accepts_a_current_schema_database_without_entries()
    {
        using var database = new SqliteTestDatabase(nameof(ValidateForEditor_accepts_a_current_schema_database_without_entries));
        await using (var context = database.CreateContext())
        {
            await context.Database.MigrateAsync(TestContext.Current.CancellationToken);
        }

        var result = await GamebookDatabaseValidator.ValidateForEditor(
            database.DatabasePath,
            TestContext.Current.CancellationToken);

        result.Should().BeOfType<GamebookDatabaseValidationResultBase.Valid>();
        await using var verificationContext = database.CreateContext();
        (await verificationContext.Entries.CountAsync(TestContext.Current.CancellationToken)).Should().Be(0);
    }

    [Fact]
    public async Task Validate_rejects_forged_current_migration_history_with_missing_mapped_tables_without_mutating_database()
    {
        var testCases = new[]
        {
            (ForReader: false, TableName: "Entries"),
            (ForReader: false, TableName: "Paragraphs"),
            (ForReader: false, TableName: "Choices"),
            (ForReader: false, TableName: "GamebookConfiguration"),
            (ForReader: true, TableName: "Entries"),
            (ForReader: true, TableName: "Paragraphs"),
            (ForReader: true, TableName: "Choices"),
            (ForReader: true, TableName: "GamebookConfiguration"),
        };

        foreach (var (forReader, tableName) in testCases)
        {
            using var database = new SqliteTestDatabase(
                $"MissingMappedTable_{forReader}_{tableName}");
            IReadOnlyList<string> appliedMigrations;
            await using (var context = database.CreateContext())
            {
                await context.Database.MigrateAsync(TestContext.Current.CancellationToken);
                appliedMigrations =
                    [.. await context.Database.GetAppliedMigrationsAsync(TestContext.Current.CancellationToken)];
            }

            await ExecuteAsync(database.DatabasePath, ForeignKeyEnforcement.Disabled, $"DROP TABLE \"{tableName}\"");
            var schemaBeforeValidation = await GetSchemaAsync(database.DatabasePath);
            var contentsBeforeValidation = await File.ReadAllBytesAsync(
                database.DatabasePath,
                TestContext.Current.CancellationToken);

            var validator = new GamebookDatabaseValidator();
            var result = forReader
                ? await GamebookDatabaseValidator.ValidateForReader(database.DatabasePath, TestContext.Current.CancellationToken)
                : await GamebookDatabaseValidator.ValidateForEditor(database.DatabasePath, TestContext.Current.CancellationToken);

            var invalid = result.Should().BeOfType<GamebookDatabaseValidationResultBase.Invalid>().Which;
            invalid.Error.Should().BeOfType<GamebookDatabaseInvalidSchema>();
            (await GetAppliedMigrationsAsync(database.DatabasePath)).Should().Equal(appliedMigrations);
            (await TableExistsAsync(database.DatabasePath, tableName)).Should().BeFalse();
            (await GetSchemaAsync(database.DatabasePath)).Should().Equal(schemaBeforeValidation);
            (await File.ReadAllBytesAsync(database.DatabasePath, TestContext.Current.CancellationToken)).Should().Equal(contentsBeforeValidation);
        }
    }

    [Fact]
    public async Task Validate_rejects_forged_current_migration_history_with_dropped_mapped_column_without_mutating_database()
    {
        var testCases = new[] { false, true };

        foreach (var forReader in testCases)
        {
            using var database = new SqliteTestDatabase(
                $"DroppedMappedColumn_{forReader}");
            IReadOnlyList<string> appliedMigrations;
            await using (var context = database.CreateContext())
            {
                await context.Database.MigrateAsync(TestContext.Current.CancellationToken);
                appliedMigrations =
                    [.. await context.Database.GetAppliedMigrationsAsync(TestContext.Current.CancellationToken)];
            }

            await ExecuteAsync(
                database.DatabasePath,
                ForeignKeyEnforcement.Disabled,
                "ALTER TABLE \"Paragraphs\" DROP COLUMN \"Text\"");
            var schemaBeforeValidation = await GetSchemaAsync(database.DatabasePath);
            var contentsBeforeValidation = await File.ReadAllBytesAsync(
                database.DatabasePath,
                TestContext.Current.CancellationToken);

            var validator = new GamebookDatabaseValidator();
            var result = forReader
                ? await GamebookDatabaseValidator.ValidateForReader(database.DatabasePath, TestContext.Current.CancellationToken)
                : await GamebookDatabaseValidator.ValidateForEditor(database.DatabasePath, TestContext.Current.CancellationToken);

            var invalid = result.Should().BeOfType<GamebookDatabaseValidationResultBase.Invalid>().Which;
            invalid.Error.Should().BeOfType<GamebookDatabaseInvalidSchema>();
            (await GetAppliedMigrationsAsync(database.DatabasePath)).Should().Equal(appliedMigrations);
            (await ColumnExistsAsync(database.DatabasePath, "Paragraphs", "Text")).Should().BeFalse();
            (await GetSchemaAsync(database.DatabasePath)).Should().Equal(schemaBeforeValidation);
            (await File.ReadAllBytesAsync(database.DatabasePath, TestContext.Current.CancellationToken)).Should().Equal(contentsBeforeValidation);
        }
    }

    [Theory]
    [InlineData(SchemaDefect.EntriesView)]
    [InlineData(SchemaDefect.MissingParagraphForeignKey)]
    [InlineData(SchemaDefect.MissingConfigurationPrimaryKey)]
    [InlineData(SchemaDefect.MissingSingletonCheck)]
    [InlineData(SchemaDefect.CommentedSingletonCheck)]
    [InlineData(SchemaDefect.PartialChoiceIndex)]
    public async Task Validate_rejects_forged_current_migration_history_with_invalid_schema_metadata_without_mutating_database(
        SchemaDefect defect)
    {
        var testCases = new[] { false, true };

        foreach (var forReader in testCases)
        {
            using var database = new SqliteTestDatabase(
                $"InvalidSchemaMetadata_{defect}_{forReader}");
            await using (var context = database.CreateContext())
            {
                await context.Database.MigrateAsync(TestContext.Current.CancellationToken);
            }

            var appliedMigrations = await GetAppliedMigrationsAsync(database.DatabasePath);
            await ApplySchemaCorruptionAsync(database.DatabasePath, defect);
            var schemaBeforeValidation = await GetSchemaAsync(database.DatabasePath);
            var contentsBeforeValidation = await File.ReadAllBytesAsync(
                database.DatabasePath,
                TestContext.Current.CancellationToken);

            var validator = new GamebookDatabaseValidator();
            var result = forReader
                ? await GamebookDatabaseValidator.ValidateForReader(database.DatabasePath, TestContext.Current.CancellationToken)
                : await GamebookDatabaseValidator.ValidateForEditor(database.DatabasePath, TestContext.Current.CancellationToken);

            var invalid = result.Should().BeOfType<GamebookDatabaseValidationResultBase.Invalid>().Which;
            invalid.Error.Should().BeOfType<GamebookDatabaseInvalidSchema>();
            (await GetAppliedMigrationsAsync(database.DatabasePath)).Should().Equal(appliedMigrations);
            (await GetSchemaAsync(database.DatabasePath)).Should().Equal(schemaBeforeValidation);
            (await File.ReadAllBytesAsync(database.DatabasePath, TestContext.Current.CancellationToken)).Should().Equal(contentsBeforeValidation);
        }
    }

    [Fact]
    public async Task ValidateForReader_rejects_a_current_schema_database_without_entries()
    {
        using var database = new SqliteTestDatabase(nameof(ValidateForReader_rejects_a_current_schema_database_without_entries));
        await using (var context = database.CreateContext())
        {
            await context.Database.MigrateAsync(TestContext.Current.CancellationToken);
        }

        var result = await GamebookDatabaseValidator.ValidateForReader(
            database.DatabasePath,
            TestContext.Current.CancellationToken);

        var invalid = result.Should().BeOfType<GamebookDatabaseValidationResultBase.Invalid>().Which;
        invalid.Error.Should().BeOfType<ReaderDatabaseHasNoEntries>();
    }

    [Fact]
    public async Task ValidateForReader_rejects_entries_without_a_configured_start()
    {
        using var database = new SqliteTestDatabase(nameof(ValidateForReader_rejects_entries_without_a_configured_start));
        await using (var context = database.CreateContext())
        {
            await context.Database.MigrateAsync(TestContext.Current.CancellationToken);
            context.Entries.Add(PersistenceTestData.CreateEntryEntity(PersistenceTestData.CreateEntryId("Start")));
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        var result = await GamebookDatabaseValidator.ValidateForReader(
            database.DatabasePath,
            TestContext.Current.CancellationToken);

        var invalid = result.Should().BeOfType<GamebookDatabaseValidationResultBase.Invalid>().Which;
        invalid.Error.Should().BeOfType<ReaderDatabaseStartIsNotConfigured>();
    }

    [Fact]
    public async Task ValidateForReader_rejects_a_configured_start_that_no_longer_exists()
    {
        using var database = new SqliteTestDatabase(nameof(ValidateForReader_rejects_a_configured_start_that_no_longer_exists));
        await using (var context = database.CreateContext())
        {
            await context.Database.MigrateAsync(TestContext.Current.CancellationToken);
            context.Entries.Add(PersistenceTestData.CreateEntryEntity(PersistenceTestData.CreateEntryId("Other")));
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        const string insertDanglingStart =
            """
            INSERT INTO "GamebookConfiguration" ("Id", "StartAct", "StartChapter", "StartScene", "StartEntryCode")
            VALUES (1, 'Act 1', 'Chapter 1', 'Scene 1', 'Missing')
            """;
        await ExecuteAsync(database.DatabasePath, ForeignKeyEnforcement.Disabled, insertDanglingStart);

        var result = await GamebookDatabaseValidator.ValidateForReader(
            database.DatabasePath,
            TestContext.Current.CancellationToken);

        var invalid = result.Should().BeOfType<GamebookDatabaseValidationResultBase.Invalid>().Which;
        invalid.Error.Should().BeOfType<ReaderDatabaseStartIsDangling>();
    }

    private static async Task MigrateWithStartEntry(SqliteTestDatabase database)
    {
        await using var context = database.CreateContext();
        await context.Database.MigrateAsync(TestContext.Current.CancellationToken);
        context.Entries.Add(PersistenceTestData.CreateEntryEntity(PersistenceTestData.CreateEntryId("Start")));
        context.GamebookConfiguration.Add(new GamebookConfigurationEntity
        {
            StartAct = "Act 1",
            StartChapter = "Chapter 1",
            StartScene = "Scene 1",
            StartEntryCode = "Start",
        });
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private static async Task ApplySchemaCorruptionAsync(string databasePath, SchemaDefect defect)
    {
        switch (defect)
        {
            case SchemaDefect.EntriesView:
                await ExecuteAsync(databasePath, ForeignKeyEnforcement.Disabled, "DROP TABLE \"Entries\"");
                const string createEntriesView =
                    """
                    CREATE VIEW "Entries" AS
                    SELECT
                        '' AS "Act",
                        '' AS "Chapter",
                        '' AS "Scene",
                        '' AS "Code"
                    WHERE 0;
                    """;
                await ExecuteAsync(databasePath, ForeignKeyEnforcement.Disabled, createEntriesView);
                return;

            case SchemaDefect.MissingParagraphForeignKey:
                await ExecuteAsync(databasePath, ForeignKeyEnforcement.Disabled, "DROP TABLE \"Paragraphs\"");
                const string createParagraphsWithoutForeignKey =
                    """
                    CREATE TABLE "Paragraphs" (
                        "Act" TEXT NOT NULL,
                        "Chapter" TEXT NOT NULL,
                        "Scene" TEXT NOT NULL,
                        "EntryCode" TEXT NOT NULL,
                        "Ordinal" INTEGER NOT NULL,
                        "Text" TEXT NOT NULL,
                        CONSTRAINT "PK_Paragraphs" PRIMARY KEY ("Act", "Chapter", "Scene", "EntryCode", "Ordinal")
                    );
                    """;
                await ExecuteAsync(databasePath, ForeignKeyEnforcement.Disabled, createParagraphsWithoutForeignKey);
                return;

            case SchemaDefect.MissingConfigurationPrimaryKey:
            case SchemaDefect.MissingSingletonCheck:
            case SchemaDefect.CommentedSingletonCheck:
                await RebuildGamebookConfigurationAsync(databasePath, defect);
                return;

            case SchemaDefect.PartialChoiceIndex:
                await ExecuteAsync(
                    databasePath,
                    ForeignKeyEnforcement.Disabled,
                    "DROP INDEX \"IX_Choices_TargetAct_TargetChapter_TargetScene_TargetEntryCode\"");
                const string createPartialChoiceIndex =
                    """
                    CREATE INDEX "IX_Choices_TargetAct_TargetChapter_TargetScene_TargetEntryCode"
                    ON "Choices" ("TargetAct", "TargetChapter", "TargetScene", "TargetEntryCode")
                    WHERE "TargetAct" IS NOT NULL;
                    """;
                await ExecuteAsync(databasePath, ForeignKeyEnforcement.Disabled, createPartialChoiceIndex);
                return;

            default:
                throw new ArgumentOutOfRangeException(nameof(defect));
        }
    }

    private static async Task RebuildGamebookConfigurationAsync(
        string databasePath,
        SchemaDefect defect)
    {
        await ExecuteAsync(databasePath, ForeignKeyEnforcement.Disabled, "DROP TABLE \"GamebookConfiguration\"");

        var primaryKey = defect != SchemaDefect.MissingConfigurationPrimaryKey
            ? ", CONSTRAINT \"PK_GamebookConfiguration\" PRIMARY KEY (\"Id\")"
            : string.Empty;
        var singletonCheck = defect == SchemaDefect.MissingConfigurationPrimaryKey
            ? ", CONSTRAINT \"CK_GamebookConfiguration_Singleton\" CHECK (\"Id\" = 1)"
            : string.Empty;
        var singletonCheckComment = defect == SchemaDefect.CommentedSingletonCheck
            ? """
              , -- CONSTRAINT "CK_GamebookConfiguration_Singleton" CHECK ("Id" = 1)
              """
            : string.Empty;
        var startEntryConstraintSeparator = defect == SchemaDefect.CommentedSingletonCheck ? string.Empty : ",";

        var createConfiguration =
            $"""
            CREATE TABLE "GamebookConfiguration" (
                "Id" INTEGER NOT NULL,
                "StartAct" TEXT NULL,
                "StartChapter" TEXT NULL,
                "StartScene" TEXT NULL,
                "StartEntryCode" TEXT NULL
                {primaryKey}
                {singletonCheck}{singletonCheckComment}{startEntryConstraintSeparator}
                CONSTRAINT "CK_GamebookConfiguration_StartEntry" CHECK (
                    ("StartAct" IS NULL AND "StartChapter" IS NULL AND "StartScene" IS NULL AND "StartEntryCode" IS NULL)
                    OR ("StartAct" IS NOT NULL AND "StartChapter" IS NOT NULL AND "StartScene" IS NOT NULL AND "StartEntryCode" IS NOT NULL)
                ),
                CONSTRAINT "FK_GamebookConfiguration_Entries_StartAct_StartChapter_StartScene_StartEntryCode"
                    FOREIGN KEY ("StartAct", "StartChapter", "StartScene", "StartEntryCode")
                    REFERENCES "Entries" ("Act", "Chapter", "Scene", "Code") ON DELETE NO ACTION
            );
            """;
        await ExecuteAsync(databasePath, ForeignKeyEnforcement.Disabled, createConfiguration);
        const string createStartEntryIndex =
            """
            CREATE INDEX "IX_GamebookConfiguration_StartAct_StartChapter_StartScene_StartEntryCode"
            ON "GamebookConfiguration" ("StartAct", "StartChapter", "StartScene", "StartEntryCode");
            """;
        await ExecuteAsync(databasePath, ForeignKeyEnforcement.Disabled, createStartEntryIndex);
    }

    private static async Task<IReadOnlyList<string>> RemoveLastAppliedMigration(string databasePath)
    {
        var migrations = new List<string>();
        await using var connection = CreateConnection(databasePath);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using (var readCommand = connection.CreateCommand())
        {
            readCommand.CommandText = "SELECT \"MigrationId\" FROM \"__EFMigrationsHistory\" ORDER BY \"MigrationId\"";
            await using var reader = await readCommand.ExecuteReaderAsync(TestContext.Current.CancellationToken);
            while (await reader.ReadAsync(TestContext.Current.CancellationToken))
            {
                migrations.Add(reader.GetString(0));
            }
        }

        await using var deleteCommand = connection.CreateCommand();
        deleteCommand.CommandText = "DELETE FROM \"__EFMigrationsHistory\" WHERE \"MigrationId\" = $migrationId";
        deleteCommand.Parameters.AddWithValue("$migrationId", migrations.Last());
        await deleteCommand.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);

        return migrations;
    }

    private static async Task<IReadOnlyList<string>> GetAppliedMigrationsAsync(string databasePath)
    {
        var migrations = new List<string>();
        await using var connection = CreateConnection(databasePath);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT \"MigrationId\" FROM \"__EFMigrationsHistory\" ORDER BY \"MigrationId\"";
        await using var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);

        while (await reader.ReadAsync(TestContext.Current.CancellationToken))
        {
            migrations.Add(reader.GetString(0));
        }

        return migrations;
    }

    private static async Task<bool> TableExistsAsync(string databasePath, string tableName)
    {
        await using var connection = CreateConnection(databasePath);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText =
            """
            SELECT EXISTS (
                SELECT 1
                FROM sqlite_master
                WHERE type = 'table' AND name = $tableName
            );
            """;
        command.Parameters.AddWithValue("$tableName", tableName);

        return Convert.ToInt64(await command.ExecuteScalarAsync(TestContext.Current.CancellationToken)) == 1;
    }

    private static async Task<bool> ColumnExistsAsync(
        string databasePath,
        string tableName,
        string columnName)
    {
        await using var connection = CreateConnection(databasePath);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText =
            $"SELECT EXISTS (SELECT 1 FROM pragma_table_info('{tableName}') WHERE name = $columnName)";
        command.Parameters.AddWithValue("$columnName", columnName);

        return Convert.ToInt64(await command.ExecuteScalarAsync(TestContext.Current.CancellationToken)) == 1;
    }

    private static async Task<IReadOnlyList<SqliteSchemaObject>> GetSchemaAsync(string databasePath)
    {
        var schema = new List<SqliteSchemaObject>();
        await using var connection = CreateConnection(databasePath);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText =
            """
            SELECT "type", "name", "tbl_name", "sql"
            FROM sqlite_master
            WHERE "type" IN ('table', 'index', 'trigger', 'view')
            ORDER BY "type", "name";
            """;
        await using var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);

        while (await reader.ReadAsync(TestContext.Current.CancellationToken))
        {
            schema.Add(new SqliteSchemaObject(
                reader.GetString(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.IsDBNull(3) ? null : reader.GetString(3)));
        }

        return schema;
    }

    private static Task ExecuteAsync(string databasePath, string commandText, (string Name, string Value)? parameter = null) =>
        ExecuteAsync(databasePath, ForeignKeyEnforcement.Enabled, commandText, parameter);

    private static async Task ExecuteAsync(
        string databasePath,
        ForeignKeyEnforcement foreignKeys,
        string commandText,
        (string Name, string Value)? parameter = null)
    {
        await using var connection = CreateConnection(databasePath, foreignKeys);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = commandText;

        if (parameter is { } value)
        {
            command.Parameters.AddWithValue(value.Name, value.Value);
        }

        await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }

    private static SqliteConnection CreateConnection(string databasePath, ForeignKeyEnforcement foreignKeys = ForeignKeyEnforcement.Enabled) =>
        new(
            new SqliteConnectionStringBuilder
            {
                DataSource = databasePath,
                ForeignKeys = foreignKeys == ForeignKeyEnforcement.Enabled,
                Pooling = false,
            }.ToString());

    private sealed record SqliteSchemaObject(
        string Type,
        string Name,
        string TableName,
        string? Sql);
}
