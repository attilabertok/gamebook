using System.Collections.Immutable;
using Gamebook.Domain;
using Gamebook.Infrastructure.Persistence;
using Gamebook.Infrastructure.Persistence.Entities;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SQLitePCL;

namespace Gamebook.Infrastructure.Tests;

public sealed class EfEntrySourceTests
{
    [Fact]
    public async Task LoadEntry_reconstructs_entry_with_ordered_unicode_paragraphs_and_choices()
    {
        using var database = new SqliteTestDatabase(nameof(LoadEntry_reconstructs_entry_with_ordered_unicode_paragraphs_and_choices));

        await using (var context = database.CreateContext())
        {
            await context.Database.MigrateAsync(TestContext.Current.CancellationToken);

            context.Entries.AddRange(
                PersistenceTestData.CreateEntryEntity("Act 1", "Chapter 1", "Scene 1", "1"),
                PersistenceTestData.CreateEntryEntity("Act 1", "Chapter 1", "Scene 1", "2A"),
                PersistenceTestData.CreateEntryEntity("Act 1", "Chapter 1", "Scene 1", "2B"));
            context.Paragraphs.AddRange(
                new ParagraphEntity
                {
                    Act = "Act 1",
                    Chapter = "Chapter 1",
                    Scene = "Scene 1",
                    EntryCode = "1",
                    Ordinal = 2,
                    Text = "第二段：灯笼在风中轻轻摇晃。"
                },
                new ParagraphEntity
                {
                    Act = "Act 1",
                    Chapter = "Chapter 1",
                    Scene = "Scene 1",
                    EntryCode = "1",
                    Ordinal = 1,
                    Text = "Первый абзац: шаги гулко звучат в пустом зале."
                });
            context.Choices.AddRange(
                new ChoiceEntity
                {
                    SourceAct = "Act 1",
                    SourceChapter = "Chapter 1",
                    SourceScene = "Scene 1",
                    SourceEntryCode = "1",
                    Ordinal = 2,
                    Text = "Follow the silver thread",
                    TargetAct = "Act 1",
                    TargetChapter = "Chapter 1",
                    TargetScene = "Scene 1",
                    TargetEntryCode = "2B"
                },
                new ChoiceEntity
                {
                    SourceAct = "Act 1",
                    SourceChapter = "Chapter 1",
                    SourceScene = "Scene 1",
                    SourceEntryCode = "1",
                    Ordinal = 1,
                    Text = "Open the cedar door",
                    TargetAct = "Act 1",
                    TargetChapter = "Chapter 1",
                    TargetScene = "Scene 1",
                    TargetEntryCode = "2A"
                });

            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        var source = new EfEntrySource(database.CreateFactory());

        var result = await source.LoadEntry(
            PersistenceTestData.CreateEntryId("Act 1", "Chapter 1", "Scene 1", "1"),
            TestContext.Current.CancellationToken);

        var entry = PersistenceTestData.UnwrapSuccess(result);

        Assert.Equal(
            new Entry(
                PersistenceTestData.CreateEntryId("Act 1", "Chapter 1", "Scene 1", "1"),
                [
                    new Paragraph("Первый абзац: шаги гулко звучат в пустом зале."),
                    new Paragraph("第二段：灯笼在风中轻轻摇晃。")
                ],
                [
                    new Choice("Open the cedar door", PersistenceTestData.CreateEntryId("Act 1", "Chapter 1", "Scene 1", "2A")),
                    new Choice("Follow the silver thread", PersistenceTestData.CreateEntryId("Act 1", "Chapter 1", "Scene 1", "2B"))
                ]),
            entry);
    }

    [Fact]
    public async Task LoadEntry_returns_entry_not_found_when_absent()
    {
        using var database = new SqliteTestDatabase(nameof(LoadEntry_returns_entry_not_found_when_absent));

        await using (var context = database.CreateContext())
        {
            await context.Database.MigrateAsync(TestContext.Current.CancellationToken);
        }

        var source = new EfEntrySource(database.CreateFactory());
        var missingId = PersistenceTestData.CreateEntryId("Act 9", "Chapter 9", "Scene 9", "404");

        var result = await source.LoadEntry(missingId, TestContext.Current.CancellationToken);

        var error = PersistenceTestData.UnwrapFailure(result);

        Assert.Equal(new EntryNotFound(missingId), error);
    }

    [Fact]
    public async Task GetEntryIds_returns_ordered_ids_including_alphanumeric_codes()
    {
        using var database = new SqliteTestDatabase(nameof(GetEntryIds_returns_ordered_ids_including_alphanumeric_codes));

        await using (var context = database.CreateContext())
        {
            await context.Database.MigrateAsync(TestContext.Current.CancellationToken);

            context.Entries.AddRange(
                PersistenceTestData.CreateEntryEntity("Act 1", "Chapter 2", "Scene 1", "3"),
                PersistenceTestData.CreateEntryEntity("Act 1", "Chapter 1", "Scene 1", "4A"),
                PersistenceTestData.CreateEntryEntity("Act 1", "Chapter 1", "Scene 1", "1"),
                PersistenceTestData.CreateEntryEntity("Act 1", "Chapter 1", "Scene 1", "2B"),
                PersistenceTestData.CreateEntryEntity("Act 1", "Chapter 1", "Scene 1", "2A"),
                PersistenceTestData.CreateEntryEntity("Act 2", "Chapter 1", "Scene 1", "1"));

            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        var source = new EfEntrySource(database.CreateFactory());

        var result = await source.GetEntryIds(TestContext.Current.CancellationToken);

        var ids = PersistenceTestData.UnwrapSuccess(result);

        Assert.Equal(
            ImmutableArray.Create(
                PersistenceTestData.CreateEntryId("Act 1", "Chapter 1", "Scene 1", "1"),
                PersistenceTestData.CreateEntryId("Act 1", "Chapter 1", "Scene 1", "2A"),
                PersistenceTestData.CreateEntryId("Act 1", "Chapter 1", "Scene 1", "2B"),
                PersistenceTestData.CreateEntryId("Act 1", "Chapter 1", "Scene 1", "4A"),
                PersistenceTestData.CreateEntryId("Act 1", "Chapter 2", "Scene 1", "3"),
                PersistenceTestData.CreateEntryId("Act 2", "Chapter 1", "Scene 1", "1")),
            ids);
    }

    [Fact]
    public async Task GetEntryIds_returns_database_failure_for_provider_open_error()
    {
        var missingDirectory = Path.Combine(
            AppContext.BaseDirectory,
            "MissingProviderPath",
            Guid.NewGuid().ToString("N"),
            "gamebook.db");
        var connectionString = $"Data Source={missingDirectory};Pooling=False";
        var options = new DbContextOptionsBuilder<GamebookDbContext>()
            .UseSqlite(connectionString)
            .Options;
        var source = new EfEntrySource(new TestDbContextFactory(options));

        var result = await source.GetEntryIds(TestContext.Current.CancellationToken);

        var error = PersistenceTestData.UnwrapFailure(result);

        Assert.IsType<DatabaseFailure>(error);
    }

    [Fact]
    public async Task SeedSampleData_is_idempotent_and_loads_complete_documented_topology()
    {
        using var database = new SqliteTestDatabase(nameof(SeedSampleData_is_idempotent_and_loads_complete_documented_topology));
        var initializer = new DatabaseInitializer(database.CreateFactory());
        var seeder = new SampleDataSeeder(database.CreateFactory());

        await initializer.Initialize(TestContext.Current.CancellationToken);
        await seeder.Seed(TestContext.Current.CancellationToken);
        await seeder.Seed(TestContext.Current.CancellationToken);

        var source = new EfEntrySource(database.CreateFactory());
        var ids = PersistenceTestData.UnwrapSuccess(
            await source.GetEntryIds(TestContext.Current.CancellationToken));
        var opening = PersistenceTestData.UnwrapSuccess(
            await source.LoadEntry(
                CreateSeededEntryId("1"),
                TestContext.Current.CancellationToken));
        var cedarDoor = PersistenceTestData.UnwrapSuccess(
            await source.LoadEntry(
                CreateSeededEntryId("2A"),
                TestContext.Current.CancellationToken));
        var silverThread = PersistenceTestData.UnwrapSuccess(
            await source.LoadEntry(
                CreateSeededEntryId("2B"),
                TestContext.Current.CancellationToken));
        var endingThree = PersistenceTestData.UnwrapSuccess(
            await source.LoadEntry(
                CreateSeededEntryId("3"),
                TestContext.Current.CancellationToken));
        var endingFourA = PersistenceTestData.UnwrapSuccess(
            await source.LoadEntry(
                CreateSeededEntryId("4A"),
                TestContext.Current.CancellationToken));
        var endingFourB = PersistenceTestData.UnwrapSuccess(
            await source.LoadEntry(
                CreateSeededEntryId("4B"),
                TestContext.Current.CancellationToken));

        Assert.Equal(
            ImmutableArray.Create(
                CreateSeededEntryId("1"),
                CreateSeededEntryId("2A"),
                CreateSeededEntryId("2B"),
                CreateSeededEntryId("3"),
                CreateSeededEntryId("4A"),
                CreateSeededEntryId("4B")),
            ids);
        Assert.Equal(
            [CreateSeededEntryId("2A"), CreateSeededEntryId("2B")],
            opening.Choices.Select(choice => choice.Target).ToImmutableArray());
        Assert.Equal(
            [CreateSeededEntryId("3"), CreateSeededEntryId("4A")],
            cedarDoor.Choices.Select(choice => choice.Target).ToImmutableArray());
        Assert.Equal(
            [CreateSeededEntryId("4B")],
            silverThread.Choices.Select(choice => choice.Target).ToImmutableArray());
        Assert.Empty(endingThree.Choices);
        Assert.Empty(endingFourA.Choices);
        Assert.Empty(endingFourB.Choices);

        await using var context = database.CreateContext();
        Assert.Equal(6, await context.Entries.CountAsync(TestContext.Current.CancellationToken));
        Assert.Equal(5, await context.Choices.CountAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task SeedSampleData_does_not_add_or_overwrite_sample_entries_when_custom_entry_exists()
    {
        using var database = new SqliteTestDatabase(nameof(SeedSampleData_does_not_add_or_overwrite_sample_entries_when_custom_entry_exists));
        var initializer = new DatabaseInitializer(database.CreateFactory());
        var seeder = new SampleDataSeeder(database.CreateFactory());
        var customEntryId = CreateSeededEntryId("1");

        await initializer.Initialize(TestContext.Current.CancellationToken);

        await using (var context = database.CreateContext())
        {
            context.Entries.Add(PersistenceTestData.CreateEntryEntity("Act 1", "Chapter 1", "Scene 1", "1"));
            context.Paragraphs.Add(
                new ParagraphEntity
                {
                    Act = "Act 1",
                    Chapter = "Chapter 1",
                    Scene = "Scene 1",
                    EntryCode = "1",
                    Ordinal = 1,
                    Text = "A custom beginning that must stay untouched."
                });

            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await seeder.Seed(TestContext.Current.CancellationToken);

        var source = new EfEntrySource(database.CreateFactory());
        var ids = PersistenceTestData.UnwrapSuccess(
            await source.GetEntryIds(TestContext.Current.CancellationToken));
        var customEntry = PersistenceTestData.UnwrapSuccess(
            await source.LoadEntry(customEntryId, TestContext.Current.CancellationToken));

        Assert.Equal([customEntryId], ids);
        Assert.Equal(
            new Entry(
                customEntryId,
                [new Paragraph("A custom beginning that must stay untouched.")],
                []),
            customEntry);

        await using var verificationContext = database.CreateContext();
        Assert.Equal(1, await verificationContext.Entries.CountAsync(TestContext.Current.CancellationToken));
        Assert.Equal(1, await verificationContext.Paragraphs.CountAsync(TestContext.Current.CancellationToken));
        Assert.Equal(0, await verificationContext.Choices.CountAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task SeedSampleData_async_skips_acquiring_a_write_lock_when_the_database_is_already_populated()
    {
        using var database = new SqliteTestDatabase(nameof(SeedSampleData_async_skips_acquiring_a_write_lock_when_the_database_is_already_populated));
        var initializer = new DatabaseInitializer(database.CreateFactory());
        var seeder = new SampleDataSeeder(database.CreateFactory());

        await initializer.Initialize(TestContext.Current.CancellationToken);

        await using (var context = database.CreateContext())
        {
            context.Entries.Add(PersistenceTestData.CreateEntryEntity("Act 9", "Chapter 9", "Scene 9", "99"));
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var blockingConnection = database.CreateConnection();
        await blockingConnection.OpenAsync(TestContext.Current.CancellationToken);
        using var blockingTransaction = blockingConnection.BeginTransaction(deferred: false);

        var exception = await Record.ExceptionAsync(() => seeder.Seed(TestContext.Current.CancellationToken));

        Assert.Null(exception);

        await using var verificationContext = database.CreateContext();
        Assert.Equal(1, await verificationContext.Entries.CountAsync(TestContext.Current.CancellationToken));
        Assert.Equal(0, await verificationContext.Paragraphs.CountAsync(TestContext.Current.CancellationToken));
        Assert.Equal(0, await verificationContext.Choices.CountAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task SeedSampleData_allows_competing_async_seed_attempts_without_duplicates()
    {
        using var database = new SqliteTestDatabase(nameof(SeedSampleData_allows_competing_async_seed_attempts_without_duplicates));
        var initializer = new DatabaseInitializer(database.CreateFactory());

        await initializer.Initialize(TestContext.Current.CancellationToken);

        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var seedAttempts = Enumerable.Range(0, 2)
            .Select(_ => Task.Run(
                async () =>
                {
                    await start.Task.WaitAsync(TestContext.Current.CancellationToken);
                    await new SampleDataSeeder(database.CreateFactory()).Seed(TestContext.Current.CancellationToken);
                },
                TestContext.Current.CancellationToken))
            .ToArray();

        start.TrySetResult();
        var exception = await Record.ExceptionAsync(() => Task.WhenAll(seedAttempts));

        Assert.Null(exception);

        await using var context = database.CreateContext();
        Assert.Equal(6, await context.Entries.CountAsync(TestContext.Current.CancellationToken));
        Assert.Equal(10, await context.Paragraphs.CountAsync(TestContext.Current.CancellationToken));
        Assert.Equal(5, await context.Choices.CountAsync(TestContext.Current.CancellationToken));
    }

    private static EntryId CreateSeededEntryId(string code) =>
        PersistenceTestData.CreateEntryId("Act 1", "Chapter 1", "Scene 1", code);
}

internal sealed class SqliteTestDatabase : IDisposable
{
    private readonly string _databaseDirectory;
    private readonly DbContextOptions<GamebookDbContext> _options;

    static SqliteTestDatabase()
    {
        Batteries_V2.Init();
    }

    public SqliteTestDatabase(string testName)
    {
        _databaseDirectory = Path.Combine(
            AppContext.BaseDirectory,
            testName,
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_databaseDirectory);

        DatabasePath = Path.Combine(_databaseDirectory, "gamebook.db");
        ConnectionString = new SqliteConnectionStringBuilder
        {
            DataSource = DatabasePath,
            ForeignKeys = true,
            Pooling = false
        }.ToString();

        _options = new DbContextOptionsBuilder<GamebookDbContext>()
            .UseSqlite(ConnectionString)
            .Options;
    }

    public string ConnectionString { get; }

    public string DatabasePath { get; }

    public SqliteConnection CreateConnection() => new(ConnectionString);

    public IDbContextFactory<GamebookDbContext> CreateFactory() => new TestDbContextFactory(_options);

    public GamebookDbContext CreateContext() => new(_options);

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();

        if (Directory.Exists(_databaseDirectory))
        {
            Directory.Delete(_databaseDirectory, recursive: true);
        }
    }
}

internal sealed class TestDbContextFactory(DbContextOptions<GamebookDbContext> options) : IDbContextFactory<GamebookDbContext>
{
    public GamebookDbContext CreateDbContext() => new(options);

    public Task<GamebookDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(CreateDbContext());
}

internal static class PersistenceTestData
{
    public static EntryEntity CreateEntryEntity(string act, string chapter, string scene, string code) =>
        new()
        {
            Act = act,
            Chapter = chapter,
            Scene = scene,
            Code = code
        };

    public static EntryId CreateEntryId(string act, string chapter, string scene, string code) =>
        new(new ActId(act), new ChapterId(chapter), new SceneId(scene), new EntryCode(code));

    public static T UnwrapSuccess<T>(Result<T, ReaderError> result) =>
        result.Match(
            onSuccess: static value => value,
            onFailure: error => throw new Xunit.Sdk.XunitException($"Expected success but received {error.GetType().Name}."));

    public static TError UnwrapFailure<T, TError>(Result<T, TError> result) =>
        result.Match(
            onSuccess: _ => throw new Xunit.Sdk.XunitException("Expected failure but received success."),
            onFailure: error => error);

    public static EntryId? UnwrapEntryIdOption(Option<EntryId> option) =>
        option.Match<EntryId?>(
            onSome: static value => value,
            onNone: static () => null);
}
