using FluentAssertions;
using Gamebook.Desktop.BookSelection;
using Gamebook.Desktop.Testing.Common.BookSelection;
using Gamebook.Editor.BookSelection;
using Gamebook.Editor.Drafts;
using Gamebook.Infrastructure.BookFiles.Creation;
using Gamebook.Infrastructure.BookFiles.Upgrades;
using Gamebook.Infrastructure.BookFiles.Validation;
using Gamebook.Infrastructure.BookFiles.Validation.Errors;

namespace Gamebook.Desktop.Tests.Acceptance.BookSelection;

public sealed partial class DatabaseSelectionWorkflowTests
{
    private const string PreviousMigration = "20260812005918_DiagnosePendingChanges";

    public enum ApplicationKind
    {
        Reader,
        Editor,
    }

    [Theory]
    [InlineData(ApplicationKind.Reader, SelectedBookDatabase.InitialMigration)]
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

    [Fact]
    public async Task Reader_open_reports_the_backup_when_the_upgraded_book_has_no_configured_start()
    {
        using var book = new SelectedBook();
        var originalHistory = await book.CreateAsync(SelectedBookDatabase.InitialMigration);
        book.Execute("DELETE FROM GamebookConfiguration");

        var error = (await FluentActions.Awaiting(() => book.OpenAsync(
                ApplicationKind.Reader, RejectActivation))
            .Should().ThrowExactlyAsync<InvalidOperationException>()).Which;

        error.Message.Should().Contain("configured start entry").And.Contain(book.CandidatePath).And.Contain(book.BackupPath());
        SelectedBook.MigrationHistory(book.CandidatePath).Should().Equal(book.KnownMigrations());
        SelectedBook.MigrationHistory(book.BackupPath()).Should().Equal(originalHistory);
    }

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
                (_, _) => Task.FromResult<GamebookDatabaseValidationResultBase>(new GamebookDatabaseValidationResultBase.Invalid(failure)),
                RejectActivation,
                cancellationToken: TestContext.Current.CancellationToken))
            .Should().ThrowExactlyAsync<InvalidOperationException>().WithMessage(message);
    }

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
                    return Task.FromResult<GamebookDatabaseValidationResultBase>(new GamebookDatabaseValidationResultBase.Valid(path));
                },
                RejectActivation,
                cancellationToken: cancellation.Token))
            .Should().ThrowExactlyAsync<OperationCanceledException>();
    }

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
        GamebookDatabaseValidationResultBase preparation = stage == GamebookDatabaseUpgradeStage.Validation
            ? new GamebookDatabaseValidationResultBase.Valid(book.CandidatePath) { BackupPath = backup }
            : new GamebookDatabaseValidationResultBase.Invalid(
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

    [Theory]
    [InlineData(ApplicationKind.Reader)]
    [InlineData(ApplicationKind.Editor)]
    public async Task Open_does_not_prepare_a_book_when_the_active_file_identity_is_unavailable(ApplicationKind application)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "This test exercises Windows file sharing.");
        using var book = new SelectedBook();
        var originalHistory = await book.CreateAsync(SelectedBookDatabase.InitialMigration);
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

    [Theory]
    [InlineData(ApplicationKind.Reader)]
    [InlineData(ApplicationKind.Editor)]
    public async Task Open_reports_the_selected_file_as_missing_even_with_an_active_book(ApplicationKind application)
    {
        using var book = new SelectedBook();
        await book.CreateAsync(SelectedBookDatabase.InitialMigration);
        book.Execute("PRAGMA journal_mode=DELETE");
        File.Move(book.CandidatePath, book.ActivePath);

        await FluentActions.Awaiting(() => book.OpenAsync(application, RejectActivation, book.ActivePath))
            .Should().ThrowExactlyAsync<InvalidOperationException>().WithMessage(new GamebookDatabaseNotFound(book.CandidatePath).Message);
    }

    [Fact]
    public async Task Editor_does_not_prepare_a_selection_retargeted_to_the_active_book_during_confirmation()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "This test exercises Windows file identity.");
        using var book = new SelectedBook();
        var originalHistory = await book.CreateAsync(SelectedBookDatabase.InitialMigration);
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
                    WindowsFileLinks.CreateHardLink(book.CandidatePath, book.ActivePath);
                    return Task.FromResult(true);
                },
                RejectActivation,
                book.ActivePath),
            TestContext.Current.CancellationToken);

        book.Backups().Should().BeEmpty();
        SelectedBook.MigrationHistory(book.ActivePath).Should().Equal(originalHistory);
    }

    [Theory]
    [InlineData(ApplicationKind.Reader)]
    [InlineData(ApplicationKind.Editor)]
    public async Task Open_ignores_a_selection_that_normalizes_to_the_active_book(ApplicationKind application)
    {
        using var book = new SelectedBook();
        var originalHistory = await book.CreateAsync(SelectedBookDatabase.InitialMigration);
        var activePath = Path.Combine(Path.GetDirectoryName(book.CandidatePath)!, ".", Path.GetFileName(book.CandidatePath));

        await book.OpenAsync(application, RejectActivation, activePath, draftState: DraftState.Unsaved);

        book.Backups().Should().BeEmpty();
        SelectedBook.MigrationHistory(book.CandidatePath).Should().Equal(originalHistory);
    }

    [Theory]
    [InlineData(ApplicationKind.Reader)]
    [InlineData(ApplicationKind.Editor)]
    public async Task Open_ignores_a_hard_link_to_the_active_book(ApplicationKind application)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "This test exercises Windows file identity.");
        using var book = new SelectedBook();
        var originalHistory = await book.CreateAsync(SelectedBookDatabase.InitialMigration);
        book.Execute("PRAGMA journal_mode=DELETE");
        WindowsFileLinks.CreateHardLink(book.ActivePath, book.CandidatePath);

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

    private sealed class SelectedBook : SelectedBookDatabase
    {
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
            Func<string, CancellationToken, Task<GamebookDatabaseValidationResultBase>> prepareAsync,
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
    }
}
