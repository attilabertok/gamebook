using Gamebook.Infrastructure.Persistence;
using Gamebook.Infrastructure.Persistence.Entities;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SQLitePCL;

namespace Gamebook.Infrastructure.Tests;

public sealed class SchemaTests : IDisposable
{
    private readonly string _databaseDirectory;
    private readonly string _databasePath;
    private readonly DbContextOptions<GamebookDbContext> _options;

    static SchemaTests()
    {
        Batteries_V2.Init();
    }

    public SchemaTests()
    {
        _databaseDirectory = Path.Combine(
            AppContext.BaseDirectory,
            "SchemaTests",
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_databaseDirectory);

        _databasePath = Path.Combine(_databaseDirectory, "gamebook.db");
        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = _databasePath,
            Pooling = false
        }.ToString();

        _options = new DbContextOptionsBuilder<GamebookDbContext>()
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
            TargetEntryCode = "A2"
        });

        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        await using var verificationContext = CreateContext();
        var choiceCount = await verificationContext.Choices.CountAsync(TestContext.Current.CancellationToken);

        Assert.Equal(1, choiceCount);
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
            TargetEntryCode = "Missing"
        });

        var exception = await Assert.ThrowsAsync<DbUpdateException>(
            () => context.SaveChangesAsync(TestContext.Current.CancellationToken));

        Assert.Contains(
            "FOREIGN KEY",
            exception.InnerException?.Message ?? exception.Message,
            StringComparison.OrdinalIgnoreCase);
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
                StartEntryCode = "Start"
            });

            await setupContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using (var context = CreateContext())
        {
            var configuration = await context.GamebookConfiguration
                .Include(configuration => configuration.StartEntry)
                .SingleAsync(TestContext.Current.CancellationToken);

            Assert.NotNull(configuration.StartEntry);

            context.Entries.Remove(configuration.StartEntry);

            var exception = await Assert.ThrowsAsync<DbUpdateException>(
                () => context.SaveChangesAsync(TestContext.Current.CancellationToken));

            Assert.Contains(
                "FOREIGN KEY",
                exception.InnerException?.Message ?? exception.Message,
                StringComparison.OrdinalIgnoreCase);
        }

        await using var verificationContext = CreateContext();
        var persistedConfiguration = await verificationContext.GamebookConfiguration
            .SingleAsync(TestContext.Current.CancellationToken);

        Assert.Equal("Act 1", persistedConfiguration.StartAct);
        Assert.Equal("Chapter 1", persistedConfiguration.StartChapter);
        Assert.Equal("Scene 1", persistedConfiguration.StartScene);
        Assert.Equal("Start", persistedConfiguration.StartEntryCode);
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();

        if (Directory.Exists(_databaseDirectory))
        {
            Directory.Delete(_databaseDirectory, recursive: true);
        }
    }

    private GamebookDbContext CreateContext() => new(_options);

    private static EntryEntity CreateEntry(string act, string chapter, string scene, string code) =>
        new()
        {
            Act = act,
            Chapter = chapter,
            Scene = scene,
            Code = code
        };
}
