using AutoFixture;
using FluentAssertions;
using Gamebook.Infrastructure.BookFiles.Upgrades;
using Gamebook.Infrastructure.BookFiles.Validation;
using Gamebook.Infrastructure.BookFiles.Validation.Errors;
using Gamebook.Infrastructure.Logging;
using Gamebook.Infrastructure.Persistence;
using Gamebook.Infrastructure.Tests.Component.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Logging;
using Serilog;
using Serilog.Core;
using Serilog.Events;

namespace Gamebook.Infrastructure.Tests.Component.BookFiles.Upgrades;

public sealed class GamebookDatabaseUpgradeServiceTests
{
    private const string Initial = "20260809045256_InitialCreate";
    private const string ProtectStart = "20260809050515_ProtectConfiguredStartDeleteBehavior";
    private const string Diagnose = "20260812005918_DiagnosePendingChanges";
    private const string Latest = "20261105013748_AddCharacters";
    private const string InsertMarker = "INSERT INTO Entries VALUES ('A', 'B', 'C', 'marker')";
    private const string CountMarker = "SELECT COUNT(*) FROM Entries WHERE Code='marker'";

    public enum BookSchema
    {
        Current,
        Future,
    }

    public enum SnapshotFault
    {
        CopyInterrupted,
        InvalidSchema,
    }

    public enum CancellationState
    {
        Requested,
        Active,
    }

    public enum PreparationRoute
    {
        Startup,
        ReaderSelection,
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(Initial)]
    [InlineData(ProtectStart)]
    [InlineData(Diagnose)]
    public async Task Upgrades_each_historical_book_and_keeps_its_standalone_snapshot(string migration)
    {
        using var database = await BookAtAsync(migration);
        var path = database.DatabasePath;
        var original = Snapshot(path);

        var result = await new GamebookDatabaseUpgradeService().PrepareForReaderAsync(path, Ct);

        var valid = result.Should().BeOfType<GamebookDatabaseValidationResultBase.Valid>().Which;
        valid.DatabasePath.Should().Be(path);
        Path.GetDirectoryName(valid.BackupPath).Should().Be(Path.GetDirectoryName(path));
        Snapshot(valid.BackupPath!).Should().Be(original);
        Snapshot(path).Story.Should().Be(original.Story);
        using var connection = Open(path);
        Read(connection, "SELECT MigrationId FROM __EFMigrationsHistory ORDER BY rowid")
            .Should().Equal(Initial, ProtectStart, Diagnose, Latest);
        Read(connection, "SELECT COUNT(*) FROM Characters").Should().Equal("0");
    }

    [Theory]
    [InlineData(BookSchema.Current)]
    [InlineData(BookSchema.Future)]
    public async Task Current_and_unrecognized_books_remain_byte_identical_without_a_backup(BookSchema schema)
    {
        using var database = await BookAtAsync(Latest);
        var path = database.DatabasePath;
        using (var writer = Open(path))
        {
            Sql(writer, "INSERT INTO Characters(Name, NameColor) VALUES ('Alice', '#123456')");
            if (schema == BookSchema.Future)
            {
                Sql(writer, "INSERT INTO __EFMigrationsHistory VALUES ('99999999999999_Future', '10')");
            }
        }

        var original = await File.ReadAllBytesAsync(path, Ct);
        var result = await new GamebookDatabaseUpgradeService().PrepareForReaderAsync(path, Ct);

        if (schema == BookSchema.Current)
        {
            result.Should().Be(new GamebookDatabaseValidationResultBase.Valid(path));
        }
        else
        {
            result.Should().BeOfType<GamebookDatabaseValidationResultBase.Invalid>().Which.Error.Should().BeOfType<GamebookDatabaseSchemaTooNew>();
        }

        (await File.ReadAllBytesAsync(path, Ct)).Should().Equal(original);
        Files(path).Should().Equal(path);
    }

    [Fact]
    public async Task Missing_book_stays_missing()
    {
        using var database = new SqliteTestDatabase(nameof(Missing_book_stays_missing));
        var result = await new GamebookDatabaseUpgradeService().PrepareForEditorAsync(database.DatabasePath, Ct);
        result.Should().BeOfType<GamebookDatabaseValidationResultBase.Invalid>().Which.Error.Should().BeOfType<GamebookDatabaseNotFound>();
        Files(database.DatabasePath).Should().BeEmpty();
    }

    [Fact]
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Usage", "xUnit1051", Justification = "Verifies positional default overload resolution.")]
    public async Task A_positional_default_token_prepares_the_selected_path_for_either_app()
    {
        using var book = new SqliteTestDatabase(nameof(A_positional_default_token_prepares_the_selected_path_for_either_app));
        var service = new GamebookDatabaseUpgradeService();

        var reader = await service.PrepareForReaderAsync(book.DatabasePath, default);
        var editor = await service.PrepareForEditorAsync(book.DatabasePath, default);

        reader.Should().Be(new GamebookDatabaseValidationResultBase.Invalid(new GamebookDatabaseNotFound(book.DatabasePath)));
        editor.Should().Be(reader);
        Files(book.DatabasePath).Should().BeEmpty();
    }

    [Fact]
    public async Task A_preexisting_backup_survives_the_next_upgrade()
    {
        using var database = await BookAtAsync(Diagnose);
        var path = database.DatabasePath;
        var existing = path + ".pre-upgrade.bak";
        var content = new Fixture().Create<string>();
        await File.WriteAllTextAsync(existing, content, Ct);

        var result = await new GamebookDatabaseUpgradeService().PrepareForEditorAsync(path, Ct);

        var backup = result.Should().BeOfType<GamebookDatabaseValidationResultBase.Valid>().Which.BackupPath;
        backup.Should().Be(path + ".pre-upgrade.1.bak");
        File.Exists(backup).Should().BeTrue();
        (await File.ReadAllTextAsync(existing, Ct)).Should().Be(content);
    }

    [Theory]
    [InlineData("-journal")]
    [InlineData("-wal")]
    [InlineData("-shm")]
    public async Task Orphaned_recovery_files_reserve_the_backup_basename(string suffix)
    {
        using var database = await BookAtAsync(Initial);
        var path = database.DatabasePath;
        var original = Snapshot(path);
        var occupied = path + ".pre-upgrade.bak";
        var recoveryContents = new Fixture().Create<byte[]>();
        await File.WriteAllBytesAsync(occupied + suffix, recoveryContents, Ct);

        var result = await new GamebookDatabaseUpgradeService().PrepareForEditorAsync(path, Ct);

        var backup = result.Should().BeOfType<GamebookDatabaseValidationResultBase.Valid>().Which.BackupPath;
        backup.Should().Be(path + ".pre-upgrade.1.bak");
        Snapshot(backup!).Should().Be(original);
        File.Exists(occupied).Should().BeFalse();
        (await File.ReadAllBytesAsync(occupied + suffix, Ct)).Should().Equal(recoveryContents);
    }

    [Theory]
    [InlineData(SnapshotFault.InvalidSchema)]
    [InlineData(SnapshotFault.CopyInterrupted)]
    public async Task Failed_or_unusable_snapshot_stops_before_migration(SnapshotFault fault)
    {
        using var database = await BookAtAsync(Initial);
        var path = database.DatabasePath;
        var original = Snapshot(path);
        var service = new GamebookDatabaseUpgradeService(null, (_, destination) =>
        {
            Sql(destination, "CREATE TABLE Unrelated (Id INTEGER)");
            if (fault == SnapshotFault.CopyInterrupted)
            {
                throw new IOException("Insufficient space");
            }
        });

        var result = await service.PrepareForEditorAsync(path, Ct);

        var error = UpgradeError(result);
        error.DatabasePath.Should().Be(path);
        error.Stage.Should().Be(GamebookDatabaseUpgradeStage.Backup);
        error.Message.Should().Contain(path);
        error.BackupPath.Should().BeNull();
        Snapshot(path).Should().Be(original);
        Files(path).Should().Equal(path);
    }

    [Theory]
    [InlineData(CancellationState.Active)]
    [InlineData(CancellationState.Requested)]
    public async Task Publication_failure_retains_the_verified_snapshot_and_leaves_the_source_unchanged(CancellationState cancellationState)
    {
        using var database = await BookAtAsync(Diagnose);
        var path = database.DatabasePath;
        var original = Snapshot(path);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        FileStream? observer = null;
        var service = new GamebookDatabaseUpgradeService(null, (source, destination) =>
        {
            source.BackupDatabase(destination);

            // A Windows observer can permit verification and flushing while denying a rename.
            observer = File.Open(destination.DataSource, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            if (cancellationState == CancellationState.Requested)
            {
                cancellation.Cancel();
            }
        });

        string? backup;
        try
        {
            if (cancellationState == CancellationState.Requested)
            {
                var exception = await Assert.ThrowsAsync<GamebookDatabaseUpgradeCanceledException>(
                    () => service.PrepareForEditorAsync(path, cancellation.Token));
                exception.CancellationToken.Should().Be(cancellation.Token);
                exception.DatabasePath.Should().Be(path);
                exception.Stage.Should().Be(GamebookDatabaseUpgradeStage.Backup);
                exception.GetBaseException().Should().NotBeOfType<OperationCanceledException>();
                backup = exception.BackupPath;
            }
            else
            {
                var failure = UpgradeError(await service.PrepareForEditorAsync(path, Ct));
                failure.Stage.Should().Be(GamebookDatabaseUpgradeStage.Backup);
                failure.Message.Should().Contain(path).And.Contain(failure.BackupPath!);
                backup = failure.BackupPath;
            }
        }
        finally
        {
            observer?.Dispose();
        }

        backup.Should().NotBeNull();
        Snapshot(backup!).Should().Be(original);
        Snapshot(path).Should().Be(original);
    }

    [Fact]
    public async Task Safe_diagnostics_preserve_the_failure_type_and_frames_and_hide_file_paths()
    {
        using var database = await BookAtAsync(Diagnose);
        var path = database.DatabasePath;
        var sink = new RecordingSink();
        var originalEvents = new RecordingSink();
        var cause = new IOException(path);
        using var safeSink = new SafeDiagnosticSink(new LoggerConfiguration().WriteTo.Sink(sink).CreateLogger());
        using var pipeline = new LoggerConfiguration().WriteTo.Sink(originalEvents).WriteTo.Sink(safeSink).CreateLogger();
        using var factory = LoggerFactory.Create(builder => builder.AddSerilog(pipeline));
        var service = new GamebookDatabaseUpgradeService(
            (_, _) => throw cause,
            logger: factory.CreateLogger<GamebookDatabaseUpgradeService>());

        var result = await service.PrepareForEditorAsync(path, Ct);

        UpgradeError(result).Stage.Should().Be(GamebookDatabaseUpgradeStage.Migration);
        originalEvents.Last!.Exception.Should().BeSameAs(cause);
        var diagnostic = sink.Last!;
        diagnostic.Properties["ExceptionType"].Should().Be(new ScalarValue(typeof(IOException).FullName));
        diagnostic.Exception!.ToString().Should().Contain(nameof(Safe_diagnostics_preserve_the_failure_type_and_frames_and_hide_file_paths)).And.NotContain(path);
        diagnostic.RenderMessage().Should().NotContain(path);
    }

    [Theory]
    [InlineData(CancellationState.Requested)]
    [InlineData(CancellationState.Active)]
    public async Task Failure_after_a_committed_write_retains_the_original_snapshot(CancellationState cancellationState)
    {
        using var database = await BookAtAsync(Diagnose);
        var path = database.DatabasePath;
        var original = Snapshot(path);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        var service = new GamebookDatabaseUpgradeService((connection, token) =>
        {
            Sql(connection, InsertMarker);
            if (cancellationState == CancellationState.Requested)
            {
                cancellation.Cancel();
                token.ThrowIfCancellationRequested();
            }

            throw new InvalidOperationException("Migration failed");
        });

        string? backup;
        if (cancellationState == CancellationState.Requested)
        {
            var exception = await Assert.ThrowsAsync<GamebookDatabaseUpgradeCanceledException>(
                () => service.PrepareForEditorAsync(path, cancellation.Token));
            exception.CancellationToken.Should().Be(cancellation.Token);
            exception.Message.Should().Contain(path).And.Contain(exception.BackupPath);
            exception.Stage.Should().Be(GamebookDatabaseUpgradeStage.Migration);
            backup = exception.BackupPath;
        }
        else
        {
            var error = UpgradeError(await service.PrepareForEditorAsync(path, Ct));
            error.Message.Should().Contain(path).And.Contain(error.BackupPath!);
            error.Stage.Should().Be(GamebookDatabaseUpgradeStage.Migration);
            backup = error.BackupPath;
        }

        Snapshot(backup!).Should().Be(original);
        using var source = Open(path);
        Read(source, CountMarker).Should().Equal("1");
        Read(source, "SELECT MigrationId FROM __EFMigrationsHistory ORDER BY rowid").Should().Equal(Initial, ProtectStart, Diagnose);
    }

    [Fact]
    public async Task History_changed_after_classification_is_rejected_under_ownership_without_a_backup()
    {
        using var database = await BookAtAsync(Initial);
        var path = database.DatabasePath;
        var classification = await GamebookDatabaseValidator.ClassifyForUpgradeAsync(path, Ct);
        var candidate = classification.Should().BeOfType<GamebookDatabaseClassificationBase.Upgradeable>().Which;
        using (var writer = Open(path))
        {
            Sql(writer, "INSERT INTO __EFMigrationsHistory VALUES ('99999999999999_Future','10')");
        }

        var original = Snapshot(path);
        var result = await new GamebookDatabaseUpgradeService().UpgradeAsync(new GamebookDatabaseSelection(candidate.DatabasePath, GamebookDatabaseConsumer.Editor), Ct);

        result.Should().BeOfType<GamebookDatabaseValidationResultBase.Invalid>().Which.Error.Should().BeOfType<GamebookDatabaseSchemaTooNew>();
        Snapshot(path).Should().Be(original);
        Files(path).Should().Equal(path);
    }

    [Fact]
    public async Task Cancellation_during_online_copy_publishes_the_snapshot_without_starting_migration()
    {
        using var database = await BookAtAsync(Initial);
        var path = database.DatabasePath;
        var original = Snapshot(path);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        var service = new GamebookDatabaseUpgradeService(null, (source, destination) =>
        {
            source.BackupDatabase(destination);
            cancellation.Cancel();
        });

        var exception = await Assert.ThrowsAsync<GamebookDatabaseUpgradeCanceledException>(
            () => service.PrepareForEditorAsync(path, cancellation.Token));

        exception.CancellationToken.Should().Be(cancellation.Token);
        exception.Stage.Should().Be(GamebookDatabaseUpgradeStage.Backup);
        Snapshot(exception.BackupPath).Should().Be(original);
        Snapshot(path).Should().Be(original);
    }

    [Fact]
    public async Task Prior_cancellation_leaves_the_old_book_alone()
    {
        using var database = await BookAtAsync(Initial);
        var path = database.DatabasePath;
        var original = await File.ReadAllBytesAsync(path, Ct);
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => new GamebookDatabaseUpgradeService().PrepareForEditorAsync(path, cancelled.Token));

        (await File.ReadAllBytesAsync(path, Ct)).Should().Equal(original);
        Files(path).Should().Equal(path);
    }

    [Theory]
    [InlineData(PreparationRoute.Startup)]
    [InlineData(PreparationRoute.ReaderSelection)]
    public async Task Startup_accepts_an_unconfigured_start_and_selected_reader_reports_the_backup(PreparationRoute route)
    {
        using var database = await BookAtAsync(Diagnose);
        var path = database.DatabasePath;
        using (var writer = Open(path))
        {
            Sql(writer, "DELETE FROM GamebookConfiguration");
        }

        var service = new GamebookDatabaseUpgradeService();
        var result = route == PreparationRoute.Startup ? await service.PrepareForStartupAsync(path, Ct) : await service.PrepareForReaderAsync(path, Ct);

        if (route == PreparationRoute.Startup)
        {
            result.Should().BeOfType<GamebookDatabaseValidationResultBase.Valid>().Which.BackupPath.Should().NotBeNull();
        }
        else
        {
            var error = UpgradeError(result);
            error.Stage.Should().Be(GamebookDatabaseUpgradeStage.Validation);
            error.Message.Should().Contain(path).And.Contain(error.BackupPath!);
            File.Exists(error.BackupPath).Should().BeTrue();
        }
    }

    [Theory]
    [InlineData("wal")]
    [InlineData("delete")]
    public async Task An_existing_writer_blocks_upgrade_before_snapshot(string journal)
    {
        using var database = await BookAtAsync(Initial);
        var path = database.DatabasePath;
        using (var writer = Open(path))
        {
            Sql(writer, $"PRAGMA journal_mode={journal}");
            Sql(writer, "BEGIN IMMEDIATE");
            Sql(writer, InsertMarker);
            var result = await new GamebookDatabaseUpgradeService().PrepareForEditorAsync(path, Ct);
            result.Should().BeOfType<GamebookDatabaseValidationResultBase.Invalid>();
            Sql(writer, "COMMIT");
        }

        using var read = Open(path);
        Read(read, CountMarker).Should().Equal("1");
        Read(read, "SELECT MigrationId FROM __EFMigrationsHistory").Should().Equal(Initial);
        Directory.GetFiles(Path.GetDirectoryName(path)!, "*.bak").Should().BeEmpty();
    }

    [Theory]
    [InlineData("wal")]
    [InlineData("delete")]
    public async Task A_competing_writer_and_upgrade_cannot_enter_between_snapshot_and_migration(string journal)
    {
        using var database = await BookAtAsync(Initial);
        var path = database.DatabasePath;
        using (var setup = Open(path))
        {
            Sql(setup, $"PRAGMA journal_mode={journal}");
        }

        var service = new GamebookDatabaseUpgradeService(async (source, token) =>
        {
            using var writer = Open(path);
            var busy = Assert.Throws<SqliteException>(() => Sql(writer, InsertMarker));
            busy.SqliteErrorCode.Should().Be(5);
            var other = await new GamebookDatabaseUpgradeService().PrepareForEditorAsync(path, token);
            other.Should().BeOfType<GamebookDatabaseValidationResultBase.Invalid>();
            await using var context = new GamebookDbContext(new DbContextOptionsBuilder<GamebookDbContext>().UseSqlite(source).Options);
            await context.Database.MigrateAsync(token);
        });

        var result = await service.PrepareForEditorAsync(path, Ct);

        var backup = result.Should().BeOfType<GamebookDatabaseValidationResultBase.Valid>().Which.BackupPath;
        using var saved = Open(backup!);
        Read(saved, CountMarker).Should().Equal("0");
        using var released = Open(path);
        Sql(released, InsertMarker);
        Read(released, CountMarker).Should().Equal("1");
    }

    [Fact]
    public async Task Snapshot_includes_committed_WAL_frames_missing_from_the_main_file()
    {
        using var origin = await BookAtAsync(Initial);
        using var candidate = new SqliteTestDatabase(nameof(Snapshot_includes_committed_WAL_frames_missing_from_the_main_file));
        var path = candidate.DatabasePath;
        using (var writer = Open(origin.DatabasePath))
        {
            Sql(writer, "PRAGMA journal_mode=WAL");
            Sql(writer, "PRAGMA wal_autocheckpoint=0");
            Sql(writer, InsertMarker);
            File.Copy(origin.DatabasePath, path);
            File.Copy(origin.DatabasePath + "-wal", path + "-wal");
            var control = path + ".main-only";
            File.Copy(path, control);
            using var mainOnly = Open(control);
            Read(mainOnly, CountMarker).Should().Equal("0");
        }

        var result = await new GamebookDatabaseUpgradeService().PrepareForReaderAsync(path, Ct);

        var backup = result.Should().BeOfType<GamebookDatabaseValidationResultBase.Valid>().Which.BackupPath;
        using var saved = Open(backup!);
        Read(saved, CountMarker).Should().Equal("1");
        Read(saved, "SELECT MigrationId FROM __EFMigrationsHistory").Should().Equal(Initial);
        using var migrated = Open(path);
        Read(migrated, CountMarker).Should().Equal("1");
    }

    private static GamebookDatabaseUpgradeFailed UpgradeError(GamebookDatabaseValidationResultBase result) =>
        result.Should().BeOfType<GamebookDatabaseValidationResultBase.Invalid>().Which.Error.Should().BeOfType<GamebookDatabaseUpgradeFailed>().Which;

    private static async Task<SqliteTestDatabase> BookAtAsync(string migration)
    {
        var database = new SqliteTestDatabase(nameof(GamebookDatabaseUpgradeServiceTests));
        using var context = database.CreateContext();
        await context.GetService<IMigrator>().MigrateAsync(migration, Ct);
        using var connection = Open(database.DatabasePath);
        Sql(connection, "PRAGMA journal_mode=DELETE");
        Sql(connection, "INSERT INTO Entries VALUES ('A','B','C','start'), ('A','B','C','finish')");
        Sql(connection, "INSERT INTO Choices VALUES ('A','B','C','start',0,'Continue','A','B','C','finish')");
        Sql(connection, "INSERT INTO GamebookConfiguration (Id, StartAct, StartChapter, StartScene, StartEntryCode) VALUES (1,'A','B','C','start')");
        using var paragraph = connection.CreateCommand();
        paragraph.CommandText = "INSERT INTO Paragraphs VALUES ('A','B','C','start',0,$text)";
        paragraph.Parameters.AddWithValue("$text", new Fixture().Create<string>());
        paragraph.ExecuteNonQuery();
        return database;
    }

    private static (string Schema, string History, string Story) Snapshot(string path)
    {
        using var connection = Open(path);
        var schema = Read(connection, "SELECT type, name, tbl_name, sql FROM sqlite_schema ORDER BY type, name");
        var history = Read(connection, "SELECT * FROM __EFMigrationsHistory ORDER BY rowid");
        var story = Read(connection, "SELECT * FROM Entries ORDER BY Code")
            .Concat(Read(connection, "SELECT * FROM Paragraphs ORDER BY Ordinal"))
            .Concat(Read(connection, "SELECT * FROM Choices ORDER BY Ordinal"))
            .Concat(Read(connection, "SELECT Id, StartAct, StartChapter, StartScene, StartEntryCode FROM GamebookConfiguration"));
        return (string.Join('\n', schema), string.Join('\n', history), string.Join('\n', story));
    }

    private static SqliteConnection Open(string path)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = SqliteOpenMode.ReadWrite,
            Pooling = false,
            DefaultTimeout = 1,
        }.ToString());
        connection.Open();
        return connection;
    }

    private static void Sql(SqliteConnection connection, string statement)
    {
        using var command = connection.CreateCommand();
        command.CommandText = statement;
        command.ExecuteNonQuery();
    }

    private static string[] Read(SqliteConnection connection, string statement)
    {
        using var command = connection.CreateCommand();
        command.CommandText = statement;
        using var reader = command.ExecuteReader();
        var rows = new List<string>();
        while (reader.Read())
        {
            rows.Add(string.Join('|', Enumerable.Range(0, reader.FieldCount).Select(index => reader.GetValue(index).ToString())));
        }

        return rows.ToArray();
    }

    private static string[] Files(string path) => Directory.GetFiles(Path.GetDirectoryName(path)!);

    private sealed class RecordingSink : ILogEventSink
    {
        public LogEvent? Last { get; private set; }

        public void Emit(LogEvent logEvent) => Last = logEvent;
    }
}
