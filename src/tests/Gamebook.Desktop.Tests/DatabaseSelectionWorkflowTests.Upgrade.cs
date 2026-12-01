using System.Runtime.InteropServices;
using AutoFixture;
using FluentAssertions;
using Gamebook.Editor;
using Gamebook.Editor.ViewModels;
using Gamebook.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Gamebook.Desktop.Tests;

public sealed partial class DatabaseSelectionWorkflowTests
{
    private const string InitialMigration = "20260809045256_InitialCreate";
    private const string PreviousMigration = "20260812005918_DiagnosePendingChanges";

    public enum ApplicationKind
    {
        Reader,
        Editor,
    }

    [Trait("Category", "Acceptance")]
    [Theory]
    [InlineData(ApplicationKind.Reader, InitialMigration)]
    [InlineData(ApplicationKind.Editor, PreviousMigration)]
    public async Task Open_backs_up_and_upgrades_an_older_book_before_activation(ApplicationKind application, string migration)
    {
        using var book = new SelectedBook();
        var originalHistory = await book.CreateAsync(migration);
        var activePath = book.ActivePath;

        await book.OpenAsync(application, (selectedPath, _) =>
        {
            selectedPath.Should().Be(book.CandidatePath);
            SelectedBook.MigrationHistory(selectedPath).Should().Equal(book.KnownMigrations());
            SelectedBook.Prose(selectedPath).Should().Equal(book.Paragraph);
            var backupPath = book.BackupPath();
            SelectedBook.MigrationHistory(backupPath).Should().Equal(originalHistory);
            SelectedBook.Prose(backupPath).Should().Equal(book.Paragraph);
            activePath = selectedPath;
            return Task.CompletedTask;
        });

        activePath.Should().Be(book.CandidatePath);
    }

    [Trait("Category", "Acceptance")]
    [Theory]
    [InlineData(ApplicationKind.Reader)]
    [InlineData(ApplicationKind.Editor)]
    public async Task Open_activates_a_current_book_without_a_backup(ApplicationKind application)
    {
        using var book = new SelectedBook();
        await book.CreateAsync(migration: null);
        var activePath = book.ActivePath;

        await book.OpenAsync(application, (selectedPath, _) =>
        {
            activePath = selectedPath;
            return Task.CompletedTask;
        });

        activePath.Should().Be(book.CandidatePath);
        book.Backups().Should().BeEmpty();
        SelectedBook.Prose(book.CandidatePath).Should().Equal(book.Paragraph);
    }

    [Trait("Category", "Acceptance")]
    [Fact]
    public async Task Reader_open_reports_the_backup_when_the_upgraded_book_has_no_configured_start()
    {
        using var book = new SelectedBook();
        var originalHistory = await book.CreateAsync(InitialMigration);
        book.Execute("DELETE FROM GamebookConfiguration");

        var error = (await FluentActions.Awaiting(() => book.OpenAsync(
                ApplicationKind.Reader, RejectActivation))
            .Should().ThrowExactlyAsync<InvalidOperationException>()).Which;

        error.Message.Should().Contain("configured start entry").And.Contain(book.CandidatePath).And.Contain(book.BackupPath());
        SelectedBook.MigrationHistory(book.CandidatePath).Should().Equal(book.KnownMigrations());
        SelectedBook.MigrationHistory(book.BackupPath()).Should().Equal(originalHistory);
    }

    [Trait("Category", "Acceptance")]
    [Theory]
    [InlineData(ApplicationKind.Reader)]
    [InlineData(ApplicationKind.Editor)]
    public async Task Open_rejects_a_newer_book_without_creating_a_backup(ApplicationKind application)
    {
        using var book = new SelectedBook();
        await book.CreateAsync(migration: null);
        book.Execute("INSERT INTO __EFMigrationsHistory VALUES ('20991231235959_Future', '10.0.10')");
        var originalHistory = SelectedBook.MigrationHistory(book.CandidatePath);

        await FluentActions.Awaiting(() => book.OpenAsync(application, RejectActivation))
            .Should().ThrowExactlyAsync<InvalidOperationException>().WithMessage("*newer version*");

        book.Backups().Should().BeEmpty();
        SelectedBook.MigrationHistory(book.CandidatePath).Should().Equal(originalHistory);
    }

    [Trait("Category", "Acceptance")]
    [Fact]
    public async Task Editor_open_keeps_the_destination_untouched_when_pending_changes_are_kept()
    {
        using var book = new SelectedBook();
        await book.CreateAsync(PreviousMigration);
        book.Execute("PRAGMA journal_mode=DELETE");
        File.Copy(book.CandidatePath, book.ActivePath);
        var originalBytes = File.ReadAllBytes(book.CandidatePath);
        var workflow = new EditorDatabaseSelectionWorkflow(
            new EditorPicker(existingDatabasePath: book.CandidatePath),
            new GamebookDatabaseUpgradeService(),
            new GamebookDatabaseCreator());
        var confirmationRequested = false;

        await workflow.OpenAsync(
            new EditorBookSwitch(
                DraftState.Unsaved,
                _ =>
                {
                    confirmationRequested = true;
                    return Task.FromResult(false);
                },
                RejectActivation,
                book.ActivePath),
            TestContext.Current.CancellationToken);

        confirmationRequested.Should().BeTrue();
        book.Backups().Should().BeEmpty();
        File.ReadAllBytes(book.CandidatePath).Should().Equal(originalBytes);
    }

    [Trait("Category", "Acceptance")]
    [Theory]
    [InlineData(ApplicationKind.Reader)]
    [InlineData(ApplicationKind.Editor)]
    public async Task Open_reports_a_backup_failure_and_leaves_the_active_book_in_place(ApplicationKind application)
    {
        using var book = new SelectedBook();
        var message = $"Could not create a pre-upgrade backup for '{book.CandidatePath}'.";
        var failure = new GamebookDatabaseUpgradeFailed(book.CandidatePath, null, GamebookDatabaseUpgradeStage.Backup, message);

        await FluentActions.Awaiting(() => book.OpenWithPreparationAsync(
                application,
                (_, _) => Task.FromResult<GamebookDatabaseValidationResult>(new GamebookDatabaseValidationResult.Invalid(failure)),
                RejectActivation,
                cancellationToken: TestContext.Current.CancellationToken))
            .Should().ThrowExactlyAsync<InvalidOperationException>().WithMessage(message);
    }

    [Trait("Category", "Acceptance")]
    [Theory]
    [InlineData(ApplicationKind.Reader)]
    [InlineData(ApplicationKind.Editor)]
    public async Task Open_preserves_cancellation_with_a_recovery_copy(ApplicationKind application)
    {
        using var book = new SelectedBook();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var backup = book.CandidatePath + ".backup";

        var error = (await FluentActions.Awaiting(() => book.OpenWithPreparationAsync(
                application,
                (_, ct) =>
                {
                    cancellation.Cancel();
                    throw new GamebookDatabaseUpgradeCanceledException(
                        book.CandidatePath, backup, GamebookDatabaseUpgradeStage.Migration, new OperationCanceledException(ct));
                },
                RejectActivation,
                cancellationToken: cancellation.Token))
            .Should().ThrowExactlyAsync<GamebookDatabaseUpgradeCanceledException>()).Which;

        error.BackupPath.Should().Be(backup);
        error.CancellationToken.Should().Be(cancellation.Token);
    }

    [Trait("Category", "Acceptance")]
    [Theory]
    [InlineData(ApplicationKind.Reader)]
    [InlineData(ApplicationKind.Editor)]
    public async Task Open_does_not_activate_a_prepared_book_when_cancellation_has_been_requested(ApplicationKind application)
    {
        using var book = new SelectedBook();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);

        await FluentActions.Awaiting(() => book.OpenWithPreparationAsync(
                application,
                (path, _) =>
                {
                    cancellation.Cancel();
                    return Task.FromResult<GamebookDatabaseValidationResult>(new GamebookDatabaseValidationResult.Valid(path));
                },
                RejectActivation,
                cancellationToken: cancellation.Token))
            .Should().ThrowExactlyAsync<OperationCanceledException>();
    }

    [Trait("Category", "Acceptance")]
    [Theory]
    [InlineData(ApplicationKind.Reader, GamebookDatabaseUpgradeStage.Validation)]
    [InlineData(ApplicationKind.Editor, GamebookDatabaseUpgradeStage.Validation)]
    [InlineData(ApplicationKind.Reader, GamebookDatabaseUpgradeStage.Migration)]
    [InlineData(ApplicationKind.Editor, GamebookDatabaseUpgradeStage.Migration)]
    public async Task Open_retains_recovery_information_on_cancellation_after_preparation_returns(
        ApplicationKind application,
        GamebookDatabaseUpgradeStage stage)
    {
        using var book = new SelectedBook();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var backup = book.CandidatePath + ".backup";
        GamebookDatabaseValidationResult preparation = stage == GamebookDatabaseUpgradeStage.Validation
            ? new GamebookDatabaseValidationResult.Valid(book.CandidatePath) { BackupPath = backup }
            : new GamebookDatabaseValidationResult.Invalid(
                new GamebookDatabaseUpgradeFailed(book.CandidatePath, backup, stage, "Migration failed."));

        var error = (await FluentActions.Awaiting(() => book.OpenWithPreparationAsync(
                application,
                (_, _) =>
                {
                    cancellation.Cancel();
                    return Task.FromResult(preparation);
                },
                RejectActivation,
                cancellationToken: cancellation.Token))
            .Should().ThrowExactlyAsync<GamebookDatabaseUpgradeCanceledException>()).Which;

        error.DatabasePath.Should().Be(book.CandidatePath);
        error.BackupPath.Should().Be(backup);
        error.Stage.Should().Be(stage);
        error.CancellationToken.Should().Be(cancellation.Token);
    }

    [Trait("Category", "Acceptance")]
    [Theory]
    [InlineData(ApplicationKind.Reader)]
    [InlineData(ApplicationKind.Editor)]
    public async Task Open_does_not_prepare_a_book_when_the_active_file_identity_is_unavailable(ApplicationKind application)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "This test exercises Windows file sharing.");
        using var book = new SelectedBook();
        var originalHistory = await book.CreateAsync(InitialMigration);
        book.Execute("PRAGMA journal_mode=DELETE");
        File.Copy(book.CandidatePath, book.ActivePath);
        using var lockedActiveBook = File.Open(book.ActivePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        await FluentActions.Awaiting(() => book.OpenWithPreparationAsync(
                application,
                (_, _) => throw new Xunit.Sdk.XunitException("Preparation requires a distinct destination."),
                RejectActivation,
                book.ActivePath,
                TestContext.Current.CancellationToken))
            .Should().ThrowExactlyAsync<InvalidOperationException>().WithMessage("*verify*active book*");

        book.Backups().Should().BeEmpty();
        SelectedBook.MigrationHistory(book.CandidatePath).Should().Equal(originalHistory);
    }

    [Trait("Category", "Acceptance")]
    [Theory]
    [InlineData(ApplicationKind.Reader)]
    [InlineData(ApplicationKind.Editor)]
    public async Task Open_reports_the_selected_file_as_missing_even_with_an_active_book(ApplicationKind application)
    {
        using var book = new SelectedBook();
        await book.CreateAsync(InitialMigration);
        book.Execute("PRAGMA journal_mode=DELETE");
        File.Move(book.CandidatePath, book.ActivePath);

        await FluentActions.Awaiting(() => book.OpenAsync(application, RejectActivation, book.ActivePath))
            .Should().ThrowExactlyAsync<InvalidOperationException>().WithMessage(new GamebookDatabaseNotFound(book.CandidatePath).Message);
    }

    [Trait("Category", "Acceptance")]
    [Fact]
    public async Task Editor_does_not_prepare_a_selection_retargeted_to_the_active_book_during_confirmation()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "This test exercises Windows file identity.");
        using var book = new SelectedBook();
        var originalHistory = await book.CreateAsync(InitialMigration);
        book.Execute("PRAGMA journal_mode=DELETE");
        File.Copy(book.CandidatePath, book.ActivePath);
        var workflow = new EditorDatabaseSelectionWorkflow(
            new EditorPicker(existingDatabasePath: book.CandidatePath),
            (_, _) => throw new Xunit.Sdk.XunitException("An alias of the active book must stay unprepared."),
            (_, _) => throw new Xunit.Sdk.XunitException("Opening does not create a database."));

        await workflow.OpenAsync(
            new EditorBookSwitch(
                DraftState.Unsaved,
                _ =>
                {
                    File.Delete(book.CandidatePath);
                    CreateHardLink(book.CandidatePath, book.ActivePath);
                    return Task.FromResult(true);
                },
                RejectActivation,
                book.ActivePath),
            TestContext.Current.CancellationToken);

        book.Backups().Should().BeEmpty();
        SelectedBook.MigrationHistory(book.ActivePath).Should().Equal(originalHistory);
    }

    [Trait("Category", "Component")]
    [Fact]
    public async Task File_identity_matches_a_hard_link_and_distinguishes_a_separate_copy()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "This test exercises Windows file identity.");
        using var book = new SelectedBook();
        await book.CreateAsync(InitialMigration);
        File.Copy(book.CandidatePath, book.ActivePath);
        var alias = book.CandidatePath + ".link";
        CreateHardLink(alias, book.CandidatePath);

        GamebookDatabaseFileIdentity.FindSelectionConflict(alias, book.CandidatePath)
            .Should().BeOfType<GamebookDatabaseValidationResult.AlreadyOpen>();
        GamebookDatabaseFileIdentity.FindSelectionConflict(book.ActivePath, book.CandidatePath).Should().BeNull();
    }

    [Trait("Category", "Component")]
    [Fact]
    public async Task File_identity_checks_different_case_spellings_against_the_physical_file()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "This test exercises Windows file identity.");
        using var book = new SelectedBook();
        await book.CreateAsync(InitialMigration);
        var caseAlias = Path.Combine(Path.GetDirectoryName(book.CandidatePath)!, "SELECTED.db");
        Assert.SkipUnless(File.Exists(caseAlias), "This test requires a case-insensitive test directory.");

        GamebookDatabaseFileIdentity.FindSelectionConflict(caseAlias, book.CandidatePath)
            .Should().BeOfType<GamebookDatabaseValidationResult.AlreadyOpen>();

        using var lockedBook = File.Open(book.CandidatePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        GamebookDatabaseFileIdentity.FindSelectionConflict(caseAlias, book.CandidatePath)
            .Should().BeOfType<GamebookDatabaseValidationResult.Invalid>().Which.Error
            .Should().BeOfType<GamebookDatabaseIdentityUnavailable>();
    }

    [Trait("Category", "Acceptance")]
    [Theory]
    [InlineData(ApplicationKind.Reader)]
    [InlineData(ApplicationKind.Editor)]
    public async Task Open_ignores_a_selection_that_normalizes_to_the_active_book(ApplicationKind application)
    {
        using var book = new SelectedBook();
        var originalHistory = await book.CreateAsync(InitialMigration);
        var activePath = Path.Combine(Path.GetDirectoryName(book.CandidatePath)!, ".", Path.GetFileName(book.CandidatePath));

        await book.OpenAsync(application, RejectActivation, activePath, draftState: DraftState.Unsaved);

        book.Backups().Should().BeEmpty();
        SelectedBook.MigrationHistory(book.CandidatePath).Should().Equal(originalHistory);
    }

    [Trait("Category", "Acceptance")]
    [Theory]
    [InlineData(ApplicationKind.Reader)]
    [InlineData(ApplicationKind.Editor)]
    public async Task Open_ignores_a_hard_link_to_the_active_book(ApplicationKind application)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "This test exercises Windows file identity.");
        using var book = new SelectedBook();
        var originalHistory = await book.CreateAsync(InitialMigration);
        book.Execute("PRAGMA journal_mode=DELETE");
        CreateHardLink(book.ActivePath, book.CandidatePath);

        await book.OpenAsync(application, RejectActivation, book.ActivePath, draftState: DraftState.Unsaved);

        book.Backups().Should().BeEmpty();
        SelectedBook.MigrationHistory(book.CandidatePath).Should().Equal(originalHistory);
    }

    private static async Task OpenReaderAsync(
        ReaderDatabaseSelectionWorkflow workflow,
        Func<string, CancellationToken, Task> activateAsync,
        string? recentPath = null,
        CancellationToken cancellationToken = default)
    {
        var selection = await workflow.SelectAsync(recentPath, cancellationToken);
        await selection.Match(path => activateAsync(path, cancellationToken), () => Task.CompletedTask);
    }

    private static Task RejectActivation(string path, CancellationToken cancellationToken = default) =>
        throw new Xunit.Sdk.XunitException($"The selected database should remain inactive: {path}");

    private static void CreateHardLink(string alias, string path)
    {
        const int InvalidFunction = 1;
        const int NotSupported = 50;
        var created = TestNativeMethods.CreateHardLink(alias, path, IntPtr.Zero);
        var error = Marshal.GetLastPInvokeError();
        var unsupported = error is InvalidFunction or NotSupported;
        Assert.SkipWhen(created == 0 && unsupported, "The test output volume does not support hard links.");
        created.Should().NotBe(0, "the test hard link is required (Win32 error {0})", error);
    }

    private static class TestNativeMethods
    {
        [DllImport("kernel32.dll", EntryPoint = "CreateHardLinkW", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
        public static extern int CreateHardLink(string path, string existingPath, IntPtr securityAttributes);
    }

    private sealed class SelectedBook : IDisposable
    {
        private readonly string directory = Path.Combine(AppContext.BaseDirectory, nameof(DatabaseSelectionWorkflowTests), Guid.NewGuid().ToString("N"));

        public string CandidatePath => Path.Combine(directory, "selected.db");

        public string ActivePath => Path.Combine(directory, "active.db");

        public string Paragraph { get; } = new Fixture().Create<string>();

        public static string[] MigrationHistory(string path)
        {
            using var context = CreateContext(path, SqliteOpenMode.ReadOnly);
            return [.. context.Database.GetAppliedMigrations()];
        }

        public static string[] Prose(string path)
        {
            using var connection = new SqliteConnection(ConnectionString(path, SqliteOpenMode.ReadOnly));
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT Text FROM Paragraphs";
            using var reader = command.ExecuteReader();
            var paragraphs = new List<string>();
            while (reader.Read())
            {
                paragraphs.Add(reader.GetString(0));
            }

            return [.. paragraphs];
        }

        public async Task<string[]> CreateAsync(string? migration)
        {
            Directory.CreateDirectory(directory);
            using (var context = CreateContext(CandidatePath, SqliteOpenMode.ReadWriteCreate))
            {
                await context.GetService<IMigrator>().MigrateAsync(migration, TestContext.Current.CancellationToken);
            }

            Execute("""
                INSERT INTO Entries (Act, Chapter, Scene, Code) VALUES ('Act', 'Chapter', 'Scene', 'start');
                INSERT INTO Paragraphs (Act, Chapter, Scene, EntryCode, Ordinal, Text) VALUES ('Act', 'Chapter', 'Scene', 'start', 0, $prose);
                INSERT INTO GamebookConfiguration (Id, StartAct, StartChapter, StartScene, StartEntryCode) VALUES (1, 'Act', 'Chapter', 'Scene', 'start');
                """);
            return MigrationHistory(CandidatePath);
        }

        public Task OpenAsync(
            ApplicationKind application,
            Func<string, CancellationToken, Task> activateAsync,
            string? activePath = null,
            DraftState draftState = DraftState.Clean)
        {
            var ct = TestContext.Current.CancellationToken;
            var upgradeService = new GamebookDatabaseUpgradeService();
            if (activePath is null)
            {
                File.Copy(CandidatePath, ActivePath);
                activePath = ActivePath;
            }

            return application switch
            {
                ApplicationKind.Reader => OpenReaderAsync(new ReaderDatabaseSelectionWorkflow(new ReaderPicker(CandidatePath), upgradeService, activePath), activateAsync, cancellationToken: ct),
                ApplicationKind.Editor => new EditorDatabaseSelectionWorkflow(
                        new EditorPicker(existingDatabasePath: CandidatePath), upgradeService, new GamebookDatabaseCreator())
                    .OpenAsync(new EditorBookSwitch(draftState, _ => throw new Xunit.Sdk.XunitException("Confirmation should not be needed."), activateAsync, activePath), ct),
                _ => throw new ArgumentOutOfRangeException(nameof(application)),
            };
        }

        public Task OpenWithPreparationAsync(
            ApplicationKind application,
            Func<string, CancellationToken, Task<GamebookDatabaseValidationResult>> prepareAsync,
            Func<string, CancellationToken, Task> activateAsync,
            string? activePath = null,
            CancellationToken cancellationToken = default) =>
            application switch
            {
                ApplicationKind.Reader => OpenReaderAsync(new ReaderDatabaseSelectionWorkflow(new ReaderPicker(CandidatePath), prepareAsync, activePath), activateAsync, cancellationToken: cancellationToken),
                ApplicationKind.Editor => new EditorDatabaseSelectionWorkflow(
                        new EditorPicker(existingDatabasePath: CandidatePath),
                        prepareAsync,
                        (_, _) => throw new Xunit.Sdk.XunitException("Opening does not create a database."))
                    .OpenAsync(new EditorBookSwitch(draftState: DraftState.Clean, _ => throw new Xunit.Sdk.XunitException("The draft is clean."), activateAsync, activePath), cancellationToken),
                _ => throw new ArgumentOutOfRangeException(nameof(application)),
            };

        public string[] KnownMigrations()
        {
            using var context = CreateContext(CandidatePath, SqliteOpenMode.ReadOnly);
            return [.. context.Database.GetMigrations()];
        }

        public string[] Backups() => Directory.GetFiles(directory, "*.pre-upgrade*.bak");

        public string BackupPath() => Backups().Should().ContainSingle().Which;

        public void Execute(string statement)
        {
            using var connection = new SqliteConnection(ConnectionString(CandidatePath, SqliteOpenMode.ReadWrite));
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = statement;
            command.Parameters.AddWithValue("$prose", Paragraph);
            command.ExecuteNonQuery();
        }

        public void Dispose()
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }

        private static GamebookDbContext CreateContext(string path, SqliteOpenMode mode) => new(
            new DbContextOptionsBuilder<GamebookDbContext>().UseSqlite(ConnectionString(path, mode)).Options);

        private static string ConnectionString(string path, SqliteOpenMode mode) => new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = mode,
            Pooling = false,
            ForeignKeys = true,
        }.ConnectionString;
    }
}
