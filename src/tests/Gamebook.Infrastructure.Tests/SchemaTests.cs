using FluentAssertions;
using Gamebook.Infrastructure.Persistence;
using Gamebook.Infrastructure.Persistence.Entities;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SQLitePCL;

namespace Gamebook.Infrastructure.Tests;

public sealed class SchemaTests : IDisposable
{
    private readonly string databaseDirectory;
    private readonly DbContextOptions<GamebookDbContext> options;

    static SchemaTests()
    {
        Batteries_V2.Init();
    }

    public SchemaTests()
    {
        databaseDirectory = Path.Combine(
            AppContext.BaseDirectory,
            "SchemaTests",
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(databaseDirectory);

        var databasePath1 = Path.Combine(databaseDirectory, "gamebook.db");
        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath1,
            Pooling = false,
        }.ToString();

        options = new DbContextOptionsBuilder<GamebookDbContext>()
            .UseSqlite(connectionString)
            .Options;
    }

    [Fact]
    public async Task Saving_choice_with_existing_target_entry_succeeds()
    {
        await using var context = CreateContext();
        await context.Database.MigrateAsync(TestContext.Current.CancellationToken);

        context.Entries.AddRange(
            CreateEntry("Act 1", "Chapter 1", "Scene 1", "A1"),
            CreateEntry("Act 1", "Chapter 1", "Scene 1", "A2"));
        context.Choices.Add(new ChoiceEntity
        {
            SourceAct = "Act 1",
            SourceChapter = "Chapter 1",
            SourceScene = "Scene 1",
            SourceEntryCode = "A1",
            Ordinal = 1,
            Text = "Take the lit passage",
            TargetAct = "Act 1",
            TargetChapter = "Chapter 1",
            TargetScene = "Scene 1",
            TargetEntryCode = "A2",
        });

        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        await using var verificationContext = CreateContext();
        var choiceCount = await verificationContext.Choices.CountAsync(TestContext.Current.CancellationToken);

        choiceCount.Should().Be(1);
    }

    [Fact]
    public async Task Saving_choice_with_missing_target_entry_fails()
    {
        await using var context = CreateContext();
        await context.Database.MigrateAsync(TestContext.Current.CancellationToken);

        context.Entries.Add(CreateEntry("Act 1", "Chapter 1", "Scene 1", "A1"));
        context.Choices.Add(new ChoiceEntity
        {
            SourceAct = "Act 1",
            SourceChapter = "Chapter 1",
            SourceScene = "Scene 1",
            SourceEntryCode = "A1",
            Ordinal = 1,
            Text = "Jump into the void",
            TargetAct = "Act 1",
            TargetChapter = "Chapter 1",
            TargetScene = "Scene 1",
            TargetEntryCode = "Missing",
        });

        var exception = (await FluentActions.Awaiting(() => context.SaveChangesAsync(TestContext.Current.CancellationToken)).Should().ThrowExactlyAsync<DbUpdateException>()).Which;

        (exception.InnerException?.Message ?? exception.Message)
            .Should().ContainEquivalentOf("FOREIGN KEY");
    }

    [Fact]
    public async Task Deleting_configured_start_entry_in_tracked_context_fails_and_preserves_start()
    {
        await using (var setupContext = CreateContext())
        {
            await setupContext.Database.MigrateAsync(TestContext.Current.CancellationToken);

            setupContext.Entries.Add(CreateEntry("Act 1", "Chapter 1", "Scene 1", "Start"));
            setupContext.GamebookConfiguration.Add(new GamebookConfigurationEntity
            {
                StartAct = "Act 1",
                StartChapter = "Chapter 1",
                StartScene = "Scene 1",
                StartEntryCode = "Start",
            });

            await setupContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using (var context = CreateContext())
        {
            var configuration = await context.GamebookConfiguration
                .Include(configuration => configuration.StartEntry)
                .SingleAsync(TestContext.Current.CancellationToken);

            configuration.StartEntry.Should().NotBeNull();

            context.Entries.Remove(configuration.StartEntry);

            var exception = (await FluentActions.Awaiting(() => context.SaveChangesAsync(TestContext.Current.CancellationToken)).Should().ThrowExactlyAsync<DbUpdateException>()).Which;

            (exception.InnerException?.Message ?? exception.Message)
                .Should().ContainEquivalentOf("FOREIGN KEY");
        }

        await using var verificationContext = CreateContext();
        var persistedConfiguration = await verificationContext.GamebookConfiguration
            .SingleAsync(TestContext.Current.CancellationToken);

        persistedConfiguration.StartAct.Should().Be("Act 1");
        persistedConfiguration.StartChapter.Should().Be("Chapter 1");
        persistedConfiguration.StartScene.Should().Be("Scene 1");
        persistedConfiguration.StartEntryCode.Should().Be("Start");
    }

    [Fact]
    public async Task Characters_table_has_case_insensitive_name_key_and_colour_column()
    {
        await using var context = CreateContext();
        await context.Database.MigrateAsync(TestContext.Current.CancellationToken);

        var connection = context.Database.GetDbConnection();
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT sql FROM sqlite_master WHERE type = 'table' AND name = 'Characters'";
        var ddl = (string?)await command.ExecuteScalarAsync(TestContext.Current.CancellationToken);

        ddl.Should().NotBeNull();
        ddl.Should().Contain("\"Name\" TEXT COLLATE NOCASE NOT NULL CONSTRAINT \"PK_Characters\" PRIMARY KEY");
        ddl.Should().Contain("\"NameColor\" TEXT NOT NULL");

        context.Characters.Add(new CharacterEntity { Name = "Ann", NameColor = "#FFB300" });
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        context.Characters.Add(new CharacterEntity { Name = "ANN", NameColor = "#000000" });

        await FluentActions.Awaiting(() => context.SaveChangesAsync(TestContext.Current.CancellationToken))
            .Should().ThrowExactlyAsync<DbUpdateException>();
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();

        if (Directory.Exists(databaseDirectory))
        {
            Directory.Delete(databaseDirectory, recursive: true);
        }
    }

    private static EntryEntity CreateEntry(string act, string chapter, string scene, string code) =>
        new()
        {
            Act = act,
            Chapter = chapter,
            Scene = scene,
            Code = code,
        };

    private GamebookDbContext CreateContext() => new(options);
}
