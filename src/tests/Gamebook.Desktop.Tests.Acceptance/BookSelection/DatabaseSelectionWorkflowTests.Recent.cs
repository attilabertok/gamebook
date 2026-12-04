using AutoFixture;
using FluentAssertions;
using Gamebook.Desktop.BookSelection;
using Gamebook.Desktop.Testing.Common.BookSelection;
using Gamebook.Editor.BookSelection;
using Gamebook.Editor.Drafts;
using Gamebook.Infrastructure.BookFiles.Creation;
using Gamebook.Infrastructure.BookFiles.Upgrades;
using Gamebook.Infrastructure.BookPreferences.RecentBooks;
using Gamebook.UI.BookSelection;

namespace Gamebook.Desktop.Tests.Acceptance.BookSelection;

public sealed partial class DatabaseSelectionWorkflowTests
{
    [Theory]
    [InlineData(ApplicationKind.Reader)]
    [InlineData(ApplicationKind.Editor)]
    public async Task Recent_book_uses_the_regular_backup_upgrade_and_validation_path(ApplicationKind application)
    {
        using var book = new SelectedBook();
        await book.CreateAsync(SelectedBookDatabase.InitialMigration);
        File.Copy(book.CandidatePath, book.ActivePath);
        var store = new HistoryStore(book.CandidatePath);
        var history = new RecentBookHistory(store);
        string? prepared = null;
        Task Select(string path, CancellationToken selectionToken)
        {
            prepared = path;
            return Task.CompletedTask;
        }

        await OpenRecentBookAsync(application, book, history, Select);

        prepared.Should().Be(book.CandidatePath);
        book.Backups().Should().ContainSingle();
        SelectedBook.MigrationHistory(book.CandidatePath).Should().Equal(book.KnownMigrations());
        store.Recorded.Should().BeEmpty("preparing a selection has not yet promoted the window");
    }

    [Theory]
    [InlineData(ApplicationKind.Reader)]
    [InlineData(ApplicationKind.Editor)]
    public async Task Missing_recent_book_preserves_the_history_and_skips_activation(ApplicationKind application)
    {
        using var book = new SelectedBook();
        var history = new RecentBookHistory(new HistoryStore(book.CandidatePath));

        await FluentActions.Awaiting(() => OpenRecentBookAsync(application, book, history, RejectActivation))
            .Should().ThrowAsync<InvalidOperationException>();

        history.Load().Should().Equal(book.CandidatePath);
        File.Exists(book.CandidatePath).Should().BeFalse();
    }

    [Fact]
    public async Task Recent_selection_preserves_editor_drafts_when_already_active_or_discard_is_declined()
    {
        using var book = new SelectedBook();
        await book.CreateAsync(SelectedBookDatabase.InitialMigration);
        File.Copy(book.CandidatePath, book.ActivePath);
        var store = new HistoryStore(book.CandidatePath);
        var history = new RecentBookHistory(store);
        var workflow = new EditorDatabaseSelectionWorkflow(new EditorPicker(), new GamebookDatabaseUpgradeService(), new GamebookDatabaseCreator(), history);
        var ct = TestContext.Current.CancellationToken;
        var prompts = 0;
        Task<bool> Decline(CancellationToken confirmationToken)
        {
            prompts++;
            return Task.FromResult(false);
        }

        await workflow.OpenPathAsync(book.CandidatePath, new EditorBookSwitch(DraftState.Unsaved, Decline, RejectActivation, book.CandidatePath), ct);
        prompts.Should().Be(0);
        await workflow.OpenPathAsync(book.CandidatePath, new EditorBookSwitch(DraftState.Unsaved, Decline, RejectActivation, book.ActivePath), ct);
        prompts.Should().Be(1);
        store.Recorded.Should().BeEmpty();
        book.Backups().Should().BeEmpty();
    }

    [Theory]
    [InlineData(ApplicationKind.Reader)]
    [InlineData(ApplicationKind.Editor)]
    public async Task Picker_receives_this_apps_latest_folder_and_cancellation_preserves_history(ApplicationKind application)
    {
        var data = new Fixture();
        var newest = Path.Combine(Path.GetTempPath(), data.Create<string>(), data.Create<string>() + ".db");
        var store = new HistoryStore(newest);
        var history = new RecentBookHistory(store);
        var picker = new FolderCapturingPicker();
        var ct = TestContext.Current.CancellationToken;
        var upgrade = new GamebookDatabaseUpgradeService();
        if (application == ApplicationKind.Reader)
        {
            var selection = await new ReaderDatabaseSelectionWorkflow(picker, upgrade, recentBooks: history).SelectAsync(cancellationToken: ct);
            selection.Match(_ => false, () => true).Should().BeTrue();
        }
        else
        {
            await new EditorDatabaseSelectionWorkflow(picker, upgrade, new GamebookDatabaseCreator(), history)
                .OpenAsync(new EditorBookSwitch(DraftState.Clean, _ => throw new InvalidOperationException(), RejectActivation), ct);
        }

        picker.Suggestion.Should().Be(Path.GetDirectoryName(newest));
        store.Recorded.Should().BeEmpty();
    }

    private static Task OpenRecentBookAsync(ApplicationKind application, SelectedBook book, RecentBookHistory history, Func<string, CancellationToken, Task> select)
    {
        var upgrade = new GamebookDatabaseUpgradeService();
        var ct = TestContext.Current.CancellationToken;
        return application switch
        {
            ApplicationKind.Reader => OpenReaderAsync(
                new ReaderDatabaseSelectionWorkflow(new ReaderPicker(null), upgrade, book.ActivePath, history),
                select,
                book.CandidatePath,
                ct),
            ApplicationKind.Editor => new EditorDatabaseSelectionWorkflow(new EditorPicker(), upgrade, new GamebookDatabaseCreator(), history)
                .OpenPathAsync(book.CandidatePath, new EditorBookSwitch(DraftState.Clean, _ => throw new InvalidOperationException(), select, book.ActivePath), ct),
            _ => throw new ArgumentOutOfRangeException(nameof(application)),
        };
    }

    private sealed class HistoryStore(string existing) : IRecentBookStore
    {
        public List<string> Recorded { get; } = [];

        public IReadOnlyList<string> Load() => [existing];

        public void Record(string databasePath) => Recorded.Add(databasePath);
    }

    private sealed class FolderCapturingPicker : IDatabaseFilePicker
    {
        public string? Suggestion { get; private set; }

        public Task<DatabaseFilePickerResultBase> PickExistingDatabaseAsync(string title, string? suggestedDirectory = null, CancellationToken cancellationToken = default)
        {
            Suggestion = suggestedDirectory;
            return Task.FromResult<DatabaseFilePickerResultBase>(new DatabaseFilePickerResultBase.Cancelled());
        }

        public Task<DatabaseFilePickerResultBase> PickNewDatabaseAsync(string title, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
