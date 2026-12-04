using System.Text.Json;
using AutoFixture;
using FluentAssertions;
using Gamebook.Infrastructure.BookPreferences;
using Gamebook.Infrastructure.BookPreferences.RecentBooks;
using Gamebook.Infrastructure.Tests.Component.Persistence;

namespace Gamebook.Infrastructure.Tests.Component.BookPreferences.RecentBooks;

public sealed class RecentBookStoreTests : IDisposable
{
    private readonly TemporaryDatabaseDirectory directory = new(nameof(RecentBookStoreTests));
    private readonly Fixture fixture = new();

    private enum FailurePoint
    {
        Read,
        Replace,
    }

    [Fact]
    public void Missing_histories_start_empty_without_importing_or_changing_the_legacy_preference()
    {
        var legacyPath = directory.GetPath("database-selection.v1.json");
        var legacyPreference = JsonSerializer.Serialize(new { version = 1, databasePath = BookPath() });
        File.WriteAllText(legacyPath, legacyPreference);
        var reader = CreateStore(RecentBookApplication.Reader);
        var editor = CreateStore(RecentBookApplication.Editor);

        reader.Load().Should().BeEmpty();
        editor.Load().Should().BeEmpty();
        directory.GetFilePaths().Should().Equal(legacyPath);
        reader.Record(BookPath());
        editor.Record(BookPath());

        File.ReadAllText(legacyPath).Should().Be(legacyPreference);
    }

    [Fact]
    public void Each_application_reloads_its_own_five_most_recent_books_in_order()
    {
        var readerPaths = fixture.CreateMany<Guid>(6).Select(BookPath).ToArray();
        var editorPaths = fixture.CreateMany<Guid>(6).Select(BookPath).ToArray();
        var reader = CreateStore(RecentBookApplication.Reader);
        var editor = CreateStore(RecentBookApplication.Editor);

        foreach (var (readerPath, editorPath) in readerPaths.Zip(editorPaths))
        {
            reader.Record(readerPath);
            editor.Record(editorPath);
        }

        CreateStore(RecentBookApplication.Reader).Load().Should().Equal(readerPaths[5], readerPaths[4], readerPaths[3], readerPaths[2], readerPaths[1]);
        CreateStore(RecentBookApplication.Editor).Load().Should().Equal(editorPaths[5], editorPaths[4], editorPaths[3], editorPaths[2], editorPaths[1]);
        directory.GetFilePaths().Should().HaveCount(2);
    }

    [Fact]
    public void Recording_an_equivalent_absolute_path_promotes_it_using_its_normalized_spelling()
    {
        var path = BookPath();
        var other = BookPath();
        var store = CreateStore();
        store.Record(path);
        store.Record(other);

        store.Record(Path.Combine(directory.GetPath("subdirectory"), "..", Path.GetFileName(path)));

        store.Load().Should().Equal(path, other);
    }

    [Fact]
    public void Case_equivalence_follows_the_platform_and_preserves_the_latest_spelling()
    {
        var lower = directory.GetPath("book.db");
        var upper = directory.GetPath("BOOK.db");
        var store = CreateStore();
        store.Record(lower);
        store.Record(upper);

        store.Load().Should().Equal(OperatingSystem.IsWindows() ? [upper] : [upper, lower]);
    }

    [Fact]
    public void Record_rejects_relative_and_malformed_paths_before_creating_any_files()
    {
        var store = CreateStore();

        FluentActions.Invoking(() => store.Record("book.db")).Should().Throw<ArgumentException>();
        FluentActions.Invoking(() => store.Record(directory.GetPath("boo\0k.db"))).Should().Throw<ArgumentException>();
        FluentActions.Invoking(() => store.Record(directory.GetPath(string.Empty) + Path.DirectorySeparatorChar)).Should().Throw<ArgumentException>();

        directory.GetFilePaths().Should().BeEmpty();
    }

    [Theory]
    [InlineData("{corrupt")]
    [InlineData("null")]
    [InlineData("""{"version":2,"paths":[]}""")]
    [InlineData("""{"version":1,"paths":["relative.db"]}""")]
    [InlineData("""{"version":1,"paths":[],"unknown":true}""")]
    [InlineData("""{"version":2,"version":1,"paths":[]}""")]
    public void Invalid_or_unknown_histories_are_reported_and_preserved_verbatim(string contents)
    {
        var store = CreateStore();
        store.Record(BookPath());
        var historyPath = directory.GetFilePaths().Single();
        File.WriteAllText(historyPath, contents);

        FluentActions.Invoking(() => store.Load()).Should().Throw<InvalidDataException>();
        FluentActions.Invoking(() => store.Record(BookPath())).Should().Throw<InvalidDataException>();

        File.ReadAllText(historyPath).Should().Be(contents);
        directory.GetFilePaths().Should().Equal(historyPath);
    }

    [Fact]
    public void A_writer_that_acquires_the_lock_after_another_writer_rereads_its_update()
    {
        var first = BookPath();
        var second = BookPath();
        var firstInstance = CreateStore();
        var secondInstance = CreateStore(access: new ControlledAccess(action =>
        {
            firstInstance.Record(first);
            action();
        }));

        secondInstance.Record(second);

        firstInstance.Load().Should().Equal(second, first);
    }

    [Fact]
    public async Task Concurrent_reader_and_editor_instances_retain_every_successful_update()
    {
        var readerPaths = fixture.CreateMany<Guid>(3).Select(BookPath).ToArray();
        var editorPaths = fixture.CreateMany<Guid>(3).Select(BookPath).ToArray();
        using var start = new ManualResetEventSlim();
        var token = TestContext.Current.CancellationToken;
        var writes = readerPaths.Select(path => (Application: RecentBookApplication.Reader, Path: path))
            .Concat(editorPaths.Select(path => (Application: RecentBookApplication.Editor, Path: path)))
            .Select(item => Task.Run(
                () =>
                {
                    var store = CreateStore(item.Application);
                    start.Wait(token);
                    store.Record(item.Path);
                },
                token))
            .ToArray();

        start.Set();
        await Task.WhenAll(writes);

        CreateStore(RecentBookApplication.Reader).Load().Should().BeEquivalentTo(readerPaths);
        CreateStore(RecentBookApplication.Editor).Load().Should().BeEquivalentTo(editorPaths);
    }

    [Fact]
    public void Lock_timeout_preserves_the_existing_history()
    {
        var existing = BookPath();
        var store = CreateStore();
        store.Record(existing);
        var busy = CreateStore(access: new ControlledAccess(_ => throw new TimeoutException()));

        FluentActions.Invoking(() => busy.Load()).Should().Throw<TimeoutException>();
        FluentActions.Invoking(() => busy.Record(BookPath())).Should().Throw<TimeoutException>();

        store.Load().Should().Equal(existing);
    }

    [Fact]
    public void Failed_atomic_replacement_preserves_the_history_and_cleans_up_staging()
    {
        var store = CreateStore();
        var existing = BookPath();
        store.Record(existing);
        var historyPath = directory.GetFilePaths().Single();
        var blocked = CreateStore(files: new FailingPreferenceFileSystem(FailurePoint.Replace));

        FluentActions.Invoking(() => blocked.Record(BookPath())).Should().Throw<IOException>();

        store.Load().Should().Equal(existing);
        directory.GetFilePaths().Should().Equal(historyPath);
    }

    [Fact]
    public void Unreadable_history_is_never_overwritten()
    {
        var store = CreateStore();
        var existing = BookPath();
        store.Record(existing);
        var blocked = CreateStore(files: new FailingPreferenceFileSystem(FailurePoint.Read));

        FluentActions.Invoking(() => blocked.Load()).Should().Throw<UnauthorizedAccessException>();
        FluentActions.Invoking(() => blocked.Record(BookPath())).Should().Throw<UnauthorizedAccessException>();

        store.Load().Should().Equal(existing);
    }

    public void Dispose() => directory.Dispose();

    private RecentBookStore CreateStore(
        RecentBookApplication application = RecentBookApplication.Reader,
        IDatabaseSelectionPreferenceStoreExclusiveAccess? access = null,
        IDatabaseSelectionPreferenceStoreFileSystem? files = null) =>
        new(application, directory.GetPath(string.Empty), access, files);

    private string BookPath() => BookPath(fixture.Create<Guid>());

    private string BookPath(Guid id) => directory.GetPath($"{id:N}.db");

    private sealed class ControlledAccess(Action<Action> execute) : IDatabaseSelectionPreferenceStoreExclusiveAccess
    {
        public void Execute(Action action) => execute(action);
    }

    private sealed class FailingPreferenceFileSystem(FailurePoint failure) : IDatabaseSelectionPreferenceStoreFileSystem
    {
        private readonly PhysicalPreferenceFileSystem physical = new();

        public string ReadAllText(string path) => failure == FailurePoint.Read ? throw new UnauthorizedAccessException() : physical.ReadAllText(path);

        public void CreateDirectory(string path) => physical.CreateDirectory(path);

        public void WriteAllText(string path, string contents) => physical.WriteAllText(path, contents);

        public void ReplaceAtomically(string temporaryPath, string destinationPath) => throw new IOException();

        public void DeleteFile(string path) => physical.DeleteFile(path);
    }
}
