using AutoFixture;
using FluentAssertions;
using Gamebook.Infrastructure.BookFiles.Validation;
using Gamebook.Infrastructure.BookFiles.Validation.Errors;
using Gamebook.Infrastructure.Tests.Component.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Gamebook.Infrastructure.Tests.Component.BookFiles.Validation;

public sealed partial class GamebookDatabaseValidatorTests
{
    private const string InitialMigration = "20260809045256_InitialCreate";
    private const string ProtectStartMigration = "20260809050515_ProtectConfiguredStartDeleteBehavior";
    private const string DiagnoseMigration = "20260812005918_DiagnosePendingChanges";
    private const string CharactersMigration = "20261105013748_AddCharacters";
    private static readonly string[] MigrationIds = [InitialMigration, ProtectStartMigration, DiagnoseMigration, CharactersMigration];

    [Theory]
    [InlineData(InitialMigration)]
    [InlineData(ProtectStartMigration)]
    [InlineData(DiagnoseMigration)]
    public async Task ClassifyForUpgrade_identifies_each_historical_cutoff_without_writes(string migration)
    {
        using var database = new SqliteTestDatabase(nameof(ClassifyForUpgrade_identifies_each_historical_cutoff_without_writes));
        await MigrateToAsync(database, migration);
        await ExecuteAsync(database.DatabasePath, "ANALYZE");

        var result = await ClassifyWithoutWritesAsync(database.DatabasePath);

        var upgrade = result.Should().BeOfType<GamebookDatabaseClassificationBase.Upgradeable>().Which;
        var cutoff = Array.IndexOf(MigrationIds, migration) + 1;
        upgrade.DatabasePath.Should().Be(database.DatabasePath);
        upgrade.AppliedMigrationIds.Should().Equal(MigrationIds[..cutoff]);
        upgrade.PendingMigrationIds.Should().Equal(MigrationIds[cutoff..]);
    }

    [Fact]
    public async Task ClassifyForUpgrade_accepts_a_current_book_without_writes()
    {
        using var database = new SqliteTestDatabase(nameof(ClassifyForUpgrade_accepts_a_current_book_without_writes));
        await MigrateToAsync(database, CharactersMigration);

        var result = await ClassifyWithoutWritesAsync(database.DatabasePath);

        result.Should().Be(new GamebookDatabaseClassificationBase.Current(database.DatabasePath));
    }

    [Theory]
    [InlineData("DROP TABLE __EFMigrationsHistory")]
    [InlineData("DELETE FROM __EFMigrationsHistory")]
    [InlineData("DELETE FROM __EFMigrationsHistory WHERE MigrationId = '" + ProtectStartMigration + "'")]
    [InlineData("UPDATE __EFMigrationsHistory SET rowid = rowid + 100 WHERE MigrationId = '" + InitialMigration + "'")]
    [InlineData("DROP TABLE Paragraphs")]
    [InlineData("ALTER TABLE Entries ADD COLUMN Unexpected TEXT")]
    [InlineData("DROP INDEX IX_Choices_TargetAct_TargetChapter_TargetScene_TargetEntryCode")]
    [InlineData("CREATE TRIGGER Unexpected AFTER INSERT ON Entries BEGIN SELECT 1; END")]
    [InlineData("CREATE VIEW Unexpected AS SELECT * FROM Entries")]
    [InlineData("INSERT INTO __EFMigrationsLock (Id, Timestamp) VALUES (1, CURRENT_TIMESTAMP)")]
    [InlineData("ALTER TABLE __EFMigrationsLock ADD COLUMN Unexpected TEXT")]
    [InlineData("UPDATE __EFMigrationsHistory SET MigrationId = '99999999999999_FromTheFuture' WHERE MigrationId = '" + DiagnoseMigration + "'", typeof(GamebookDatabaseSchemaTooNew))]
    public async Task ClassifyForUpgrade_rejects_changed_historical_schema_or_history_without_writes(
        string change,
        Type? expectedError = null)
    {
        using var database = new SqliteTestDatabase(nameof(ClassifyForUpgrade_rejects_changed_historical_schema_or_history_without_writes));
        await MigrateToAsync(database, DiagnoseMigration);
        await ExecuteAsync(database.DatabasePath, change);

        var result = await ClassifyWithoutWritesAsync(database.DatabasePath);

        result.Should().BeOfType<GamebookDatabaseClassificationBase.Invalid>().Which.Error
            .Should().BeOfType(expectedError ?? typeof(GamebookDatabaseInvalidSchema));
    }

    [Fact]
    public async Task ClassifyForUpgrade_rejects_a_later_schema_claiming_the_first_cutoff()
    {
        using var database = new SqliteTestDatabase(nameof(ClassifyForUpgrade_rejects_a_later_schema_claiming_the_first_cutoff));
        await MigrateToAsync(database, ProtectStartMigration);
        await ExecuteAsync(database.DatabasePath, "DELETE FROM __EFMigrationsHistory WHERE MigrationId = $id", ("$id", ProtectStartMigration));

        var result = await ClassifyWithoutWritesAsync(database.DatabasePath);

        result.Should().BeOfType<GamebookDatabaseClassificationBase.Invalid>().Which.Error
            .Should().BeOfType<GamebookDatabaseInvalidSchema>();
    }

    [Fact]
    public async Task ClassifyForUpgrade_rejects_unrelated_sqlite_without_writes()
    {
        using var database = new SqliteTestDatabase(nameof(ClassifyForUpgrade_rejects_unrelated_sqlite_without_writes));
        await ExecuteAsync(database.DatabasePath, "CREATE TABLE Other (Id INTEGER PRIMARY KEY)");

        var result = await ClassifyWithoutWritesAsync(database.DatabasePath);

        result.Should().BeOfType<GamebookDatabaseClassificationBase.Invalid>().Which.Error
            .Should().BeOfType<GamebookDatabaseInvalidSchema>();
    }

    [Fact]
    public async Task ClassifyForUpgrade_rejects_non_sqlite_without_writes()
    {
        using var database = new SqliteTestDatabase(nameof(ClassifyForUpgrade_rejects_non_sqlite_without_writes));
        await File.WriteAllTextAsync(database.DatabasePath, new Fixture().Create<string>(), TestContext.Current.CancellationToken);

        var result = await ClassifyWithoutWritesAsync(database.DatabasePath);

        result.Should().BeOfType<GamebookDatabaseClassificationBase.Invalid>().Which.Error
            .Should().BeOfType<GamebookDatabaseNotSqlite>();
    }

    [Fact]
    public async Task ClassifyForUpgrade_leaves_a_missing_path_absent()
    {
        using var database = new SqliteTestDatabase(nameof(ClassifyForUpgrade_leaves_a_missing_path_absent));

        var result = await GamebookDatabaseValidator.ClassifyForUpgradeAsync(database.DatabasePath, TestContext.Current.CancellationToken);

        result.Should().BeOfType<GamebookDatabaseClassificationBase.Invalid>().Which.Error
            .Should().BeOfType<GamebookDatabaseNotFound>();
        File.Exists(database.DatabasePath).Should().BeFalse();
    }

    [Theory]
    [InlineData("NULL")]
    [InlineData("17")]
    [InlineData("x'12'")]
    public async Task ClassifyForUpgrade_rejects_history_with_a_non_text_id_without_writes(string storedValue)
    {
        using var database = new SqliteTestDatabase(nameof(ClassifyForUpgrade_rejects_history_with_a_non_text_id_without_writes));
        await ExecuteAsync(database.DatabasePath, "CREATE TABLE __EFMigrationsHistory (MigrationId)");
        await ExecuteAsync(database.DatabasePath, $"INSERT INTO __EFMigrationsHistory VALUES ({storedValue})");

        var result = await ClassifyWithoutWritesAsync(database.DatabasePath);

        result.Should().BeOfType<GamebookDatabaseClassificationBase.Invalid>().Which.Error
            .Should().BeOfType<GamebookDatabaseInvalidSchema>();
    }

    [Theory]
    [InlineData("\u0085")]
    [InlineData("\f")]
    [InlineData("\u2028")]
    [InlineData("\u2029")]
    public void Catalog_comparison_preserves_non_platform_separator_characters(string separator)
    {
        var value = $"first{separator}second";

        GamebookMigrationSchema.NormalizeCatalogSql(value).Should().Be(value);
        GamebookMigrationSchema.NormalizeCatalogSql("first\r\nsecond").Should().Be("first\nsecond");
    }

    [Fact]
    public async Task ClassifyForUpgrade_rejects_a_changed_historical_column_containing_a_unicode_separator()
    {
        using var database = new SqliteTestDatabase(nameof(ClassifyForUpgrade_rejects_a_changed_historical_column_containing_a_unicode_separator));
        await MigrateToAsync(database, InitialMigration);
        const string columnName = "Story\u2028Text";
        await ExecuteAsync(database.DatabasePath, $"ALTER TABLE Paragraphs RENAME COLUMN Text TO \"{columnName}\"");
        (await ColumnExistsAsync(database.DatabasePath, "Paragraphs", "Text")).Should().BeFalse();
        (await ColumnExistsAsync(database.DatabasePath, "Paragraphs", columnName)).Should().BeTrue();

        var result = await ClassifyWithoutWritesAsync(database.DatabasePath);

        result.Should().BeOfType<GamebookDatabaseClassificationBase.Invalid>().Which.Error
            .Should().BeOfType<GamebookDatabaseInvalidSchema>();
    }

    [Fact]
    public async Task ValidateAsync_by_path_verifies_the_complete_current_schema()
    {
        using var database = new SqliteTestDatabase(nameof(ValidateAsync_by_path_verifies_the_complete_current_schema));
        await MigrateToAsync(database, CharactersMigration);
        await ExecuteAsync(database.DatabasePath, "DROP TABLE Characters");

        var result = await GamebookDatabaseValidator.ValidateAsync(
            database.DatabasePath,
            GamebookDatabaseConsumer.Editor,
            TestContext.Current.CancellationToken);

        result.Should().BeOfType<GamebookDatabaseValidationResultBase.Invalid>().Which.Error
            .Should().BeOfType<GamebookDatabaseInvalidSchema>();
    }

    private static async Task MigrateToAsync(SqliteTestDatabase database, string migration)
    {
        await using var context = database.CreateContext();
        await context.GetService<IMigrator>().MigrateAsync(migration, TestContext.Current.CancellationToken);
    }

    private static async Task<GamebookDatabaseClassificationBase> ClassifyWithoutWritesAsync(string databasePath)
    {
        var ct = TestContext.Current.CancellationToken;
        var before = await File.ReadAllBytesAsync(databasePath, ct);
        var result = await GamebookDatabaseValidator.ClassifyForUpgradeAsync(databasePath, ct);
        (await File.ReadAllBytesAsync(databasePath, ct)).Should().Equal(before);
        return result;
    }
}
