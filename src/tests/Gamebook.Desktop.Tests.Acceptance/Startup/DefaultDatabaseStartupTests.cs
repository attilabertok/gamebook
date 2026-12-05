using AutoFixture;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using FluentAssertions;
using Gamebook.Desktop.Startup;
using Gamebook.Editor.Startup;
using Gamebook.Editor.Workspace;
using Gamebook.Infrastructure.Persistence;
using Gamebook.UI.Windowing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Gamebook.Desktop.Tests.Acceptance.Startup;

[Collection(nameof(AvaloniaTestCollection))]
public sealed class DefaultDatabaseStartupTests
{
    private const string InitialMigration = "20260809045256_InitialCreate";
    private const string DefaultDirectoryPrefix = "GamebookDefaultStartup-";

    public enum ApplicationKind
    {
        Reader,
        Editor,
    }

    [AvaloniaTheory]
    [InlineData(ApplicationKind.Reader, DefaultDirectoryPrefix)]
    [InlineData(ApplicationKind.Editor, DefaultDirectoryPrefix)]
    [InlineData(ApplicationKind.Reader, "Drafts;2026-")]
    [InlineData(ApplicationKind.Editor, "Drafts;2026-")]
    public async Task Startup_preserves_an_older_book_without_a_configured_start_and_keeps_its_backup(
        ApplicationKind application,
        string directoryPrefix)
    {
        using var book = new DefaultBook(directoryPrefix);
        var prose = new Fixture().Create<string>();
        await book.CreateAsync(InitialMigration);
        book.AddProse(prose);
        var originalHistory = DefaultBook.AppliedMigrations(book.DatabasePath);

        var startup = await StartDefaultAsync(application, book.BaseDirectory);
        await using var host = startup.Host;

        startup.Failure.Should().BeNull();
        startup.Window.Should().NotBeNull();
        DefaultBook.AppliedMigrations(book.DatabasePath).Should().Equal(book.KnownMigrations());
        DefaultBook.ReadProse(book.DatabasePath).Should().Equal(prose);
        book.CountEntries().Should().Be(1);
        book.CountConfiguredStarts().Should().Be(0);

        var backupPath = book.Backups().Should().ContainSingle().Which;
        DefaultBook.AppliedMigrations(backupPath).Should().Equal(originalHistory);
        DefaultBook.ReadProse(backupPath).Should().Equal(prose);
    }

    [AvaloniaTheory]
    [InlineData(ApplicationKind.Reader)]
    [InlineData(ApplicationKind.Editor)]
    public async Task Startup_displays_a_failure_for_a_newer_default_without_seeding_or_replacing_it(ApplicationKind application)
    {
        using var book = new DefaultBook();
        await book.CreateAsync(InitialMigration);
        book.ApplyUnrecognizedMigration();
        var original = File.ReadAllBytes(book.DatabasePath);

        var startup = await StartDefaultAsync(application, book.BaseDirectory);
        await using var host = startup.Host;

        startup.Window.Should().BeNull();
        host.Should().BeNull();
        startup.Failure.Should().Contain("newer version");
        var failure = application switch
        {
            ApplicationKind.Reader => DesktopComposition.CreateStartupFailureWindow(startup.Failure!),
            ApplicationKind.Editor => EditorComposition.CreateStartupFailureWindow(startup.Failure!),
            _ => throw new ArgumentOutOfRangeException(nameof(application)),
        };
        failure.GetLogicalDescendants().OfType<TextBlock>()
            .Should().Contain(text => text.Text != null && text.Text.Contains("newer version"));
        File.ReadAllBytes(book.DatabasePath).Should().Equal(original);
        book.CountEntries().Should().Be(0);
        book.Backups().Should().BeEmpty();
    }

    [AvaloniaTheory]
    [InlineData(ApplicationKind.Reader)]
    [InlineData(ApplicationKind.Editor)]
    public async Task Startup_seeds_an_empty_current_default_without_creating_a_backup(ApplicationKind application)
    {
        using var book = new DefaultBook();
        await book.CreateAsync();

        var startup = await StartDefaultAsync(application, book.BaseDirectory);
        await using var host = startup.Host;

        startup.Failure.Should().BeNull();
        startup.Window.Should().NotBeNull();
        book.CountEntries().Should().Be(6);
        book.Backups().Should().BeEmpty();
    }

    [AvaloniaFact]
    public async Task Editor_opened_empty_book_remains_empty()
    {
        using var book = new DefaultBook();
        await book.CreateAsync();

        var startup = (await EditorComposition.CreateOpenedDatabaseStartupResultAsync(book.DatabasePath))
            .Should().BeOfType<EditorStartupResultBase<MainWindow>.Ready>().Which;
        await using var host = startup.ServiceProviderHost;

        startup.Window.Should().NotBeNull();
        book.CountEntries().Should().Be(0);
        book.Backups().Should().BeEmpty();
    }

    private static async Task<(Window? Window, ServiceProviderHost? Host, string? Failure)> StartDefaultAsync(
        ApplicationKind application,
        string baseDirectory)
    {
        switch (application)
        {
            case ApplicationKind.Reader:
                var reader = await DesktopComposition.CreateStartupResultAsync(baseDirectory);
                return reader is DesktopStartupResultBase<Window>.Ready ready
                    ? (ready.Window, ready.ServiceProviderHost, null)
                    : (null, null, ((DesktopStartupResultBase<Window>.Failed)reader).Message);
            case ApplicationKind.Editor:
                var editor = await EditorComposition.CreateStartupResultAsync(baseDirectory);
                return editor is EditorStartupResultBase<Window>.Ready prepared
                    ? (prepared.Window, prepared.ServiceProviderHost, null)
                    : (null, null, ((EditorStartupResultBase<Window>.Failed)editor).Message);
            default:
                throw new ArgumentOutOfRangeException(nameof(application));
        }
    }

    private sealed class DefaultBook(string directoryPrefix = DefaultDirectoryPrefix) : IDisposable
    {
        private readonly DirectoryInfo directory = Directory.CreateTempSubdirectory(directoryPrefix);

        public string BaseDirectory => directory.FullName;

        public string DatabasePath => Path.Combine(DataDirectory, "gamebook.db");

        private string DataDirectory => Path.Combine(BaseDirectory, "data");

        public static string[] AppliedMigrations(string path)
        {
            using var context = CreateContext(path, SqliteOpenMode.ReadOnly);
            return [.. context.Database.GetAppliedMigrations()];
        }

        public static string[] ReadProse(string path)
        {
            using var context = CreateContext(path, SqliteOpenMode.ReadOnly);
            return [.. context.Database.SqlQueryRaw<string>("SELECT Text AS Value FROM Paragraphs")];
        }

        public async Task CreateAsync(string? migration = null)
        {
            Directory.CreateDirectory(DataDirectory);
            await using var context = CreateContext(DatabasePath, SqliteOpenMode.ReadWriteCreate);
            await context.GetService<IMigrator>().MigrateAsync(migration, TestContext.Current.CancellationToken);
        }

        public void AddProse(string prose)
        {
            using var context = CreateContext(DatabasePath, SqliteOpenMode.ReadWrite);
            context.Database.ExecuteSqlRaw("INSERT INTO Entries (Act, Chapter, Scene, Code) VALUES ('Act', 'Chapter', 'Scene', 'start')");
            context.Database.ExecuteSqlInterpolated($"""
                INSERT INTO Paragraphs (Act, Chapter, Scene, EntryCode, Ordinal, Text) VALUES ('Act', 'Chapter', 'Scene', 'start', 0, {prose})
                """);
        }

        public void ApplyUnrecognizedMigration()
        {
            using var context = CreateContext(DatabasePath, SqliteOpenMode.ReadWrite);
            context.Database.ExecuteSqlRaw("INSERT INTO __EFMigrationsHistory VALUES ('20991231235959_Future', '10.0.10')");
        }

        public string[] KnownMigrations()
        {
            using var context = CreateContext(DatabasePath, SqliteOpenMode.ReadOnly);
            return [.. context.Database.GetMigrations()];
        }

        public int CountEntries()
        {
            using var context = CreateContext(DatabasePath, SqliteOpenMode.ReadOnly);
            return context.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM Entries").Single();
        }

        public int CountConfiguredStarts()
        {
            using var context = CreateContext(DatabasePath, SqliteOpenMode.ReadOnly);
            return context.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM GamebookConfiguration WHERE StartEntryCode IS NOT NULL").Single();
        }

        public string[] Backups() => Directory.GetFiles(DataDirectory, "*.bak");

        public void Dispose()
        {
            var settings = new SqliteConnectionStringBuilder { DataSource = DatabasePath };
            using var connection = new SqliteConnection(settings.ConnectionString);
            SqliteConnection.ClearPool(connection);
            directory.Delete(recursive: true);
        }

        private static GamebookDbContext CreateContext(string path, SqliteOpenMode mode)
        {
            var settings = new SqliteConnectionStringBuilder
            {
                DataSource = path,
                Mode = mode,
                Pooling = false,
            };
            return new GamebookDbContext(new DbContextOptionsBuilder<GamebookDbContext>().UseSqlite(settings.ConnectionString).Options);
        }
    }
}
