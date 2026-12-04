using FluentAssertions;
using Gamebook.Domain.Entries;
using Gamebook.Domain.Errors;
using Gamebook.Domain.Foundation;
using Gamebook.Infrastructure.BookFiles.Startup;
using Gamebook.Infrastructure.BookFiles.Upgrades;
using Gamebook.Infrastructure.Persistence;
using Gamebook.Infrastructure.StartingEntry;
using Gamebook.Infrastructure.Tests.Component.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Gamebook.Infrastructure.Tests.Component.StartingEntry;

public sealed class StartEntryStoreTests
{
    [Fact]
    public async Task LoadStartEntry_returns_none_when_no_start_is_configured()
    {
        using var database = new SqliteTestDatabase(nameof(LoadStartEntry_returns_none_when_no_start_is_configured));

        await using (var context = database.CreateContext())
        {
            await context.Database.MigrateAsync(TestContext.Current.CancellationToken);
        }

        var store = new EfGamebookStartEntryStore(database.CreateFactory());

        var result = await store.LoadStartEntry(TestContext.Current.CancellationToken);

        var startEntry = PersistenceTestData.UnwrapSuccess(result);

        PersistenceTestData.UnwrapEntryIdOption(startEntry).Should().BeNull();
    }

    [Fact]
    public async Task SaveStartEntry_persists_and_loads_configured_start()
    {
        using var database = new SqliteTestDatabase(nameof(SaveStartEntry_persists_and_loads_configured_start));

        await using (var context = database.CreateContext())
        {
            await context.Database.MigrateAsync(TestContext.Current.CancellationToken);
            context.Entries.Add(PersistenceTestData.CreateEntryEntity(PersistenceTestData.CreateEntryId("4A")));
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        var store = new EfGamebookStartEntryStore(database.CreateFactory());
        var expected = PersistenceTestData.CreateEntryId("4A");

        var saveResult = await store.SaveStartEntry(
            Option<EntryId>.Some(expected),
            TestContext.Current.CancellationToken);
        var loadResult = await store.LoadStartEntry(TestContext.Current.CancellationToken);

        _ = PersistenceTestData.UnwrapSuccess(saveResult);
        var loaded = PersistenceTestData.UnwrapSuccess(loadResult);

        PersistenceTestData.UnwrapEntryIdOption(loaded).Should().Be(expected);
    }

    [Fact]
    public async Task SaveStartEntry_can_clear_an_existing_start()
    {
        using var database = new SqliteTestDatabase(nameof(SaveStartEntry_can_clear_an_existing_start));

        await using (var context = database.CreateContext())
        {
            await context.Database.MigrateAsync(TestContext.Current.CancellationToken);
            context.Entries.Add(PersistenceTestData.CreateEntryEntity(PersistenceTestData.CreateEntryId("4A")));
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        var store = new EfGamebookStartEntryStore(database.CreateFactory());
        var configuredStart = Option<EntryId>.Some(
            PersistenceTestData.CreateEntryId("4A"));

        _ = PersistenceTestData.UnwrapSuccess(
            await store.SaveStartEntry(configuredStart, TestContext.Current.CancellationToken));
        var clearResult = await store.SaveStartEntry(Option<EntryId>.None(), TestContext.Current.CancellationToken);
        var loadResult = await store.LoadStartEntry(TestContext.Current.CancellationToken);

        PersistenceTestData.UnwrapEntryIdOption(PersistenceTestData.UnwrapSuccess(clearResult)).Should().BeNull();
        PersistenceTestData.UnwrapEntryIdOption(PersistenceTestData.UnwrapSuccess(loadResult)).Should().BeNull();
    }

    [Fact]
    public async Task LoadStartEntry_returns_database_failure_for_provider_open_error()
    {
        var missingDirectory = Path.Combine(
            AppContext.BaseDirectory,
            "MissingStartStorePath",
            Guid.NewGuid().ToString("N"),
            "gamebook.db");
        var options = new DbContextOptionsBuilder<GamebookDbContext>()
            .UseSqlite($"Data Source={missingDirectory};Pooling=False")
            .Options;
        var store = new EfGamebookStartEntryStore(new TestDbContextFactory(options));

        var result = await store.LoadStartEntry(TestContext.Current.CancellationToken);

        PersistenceTestData.UnwrapFailure(result).Should().BeOfType<DatabaseFailure>();
    }

    [Fact]
    public async Task SaveStartEntry_returns_database_failure_when_configured_entry_is_missing()
    {
        using var database = new SqliteTestDatabase(nameof(SaveStartEntry_returns_database_failure_when_configured_entry_is_missing));

        await using (var context = database.CreateContext())
        {
            await context.Database.MigrateAsync(TestContext.Current.CancellationToken);
        }

        var store = new EfGamebookStartEntryStore(database.CreateFactory());

        var result = await store.SaveStartEntry(
            Option<EntryId>.Some(PersistenceTestData.CreateEntryId("4A")),
            TestContext.Current.CancellationToken);

        PersistenceTestData.UnwrapFailure(result).Should().BeOfType<DatabaseFailure>();
    }

    [Fact]
    public async Task DatabaseInitializer_applies_pending_migrations()
    {
        using var database = new SqliteTestDatabase(nameof(DatabaseInitializer_applies_pending_migrations));
        var initializer = new DatabaseInitializer(database.CreateFactory());

        await initializer.Initialize(TestContext.Current.CancellationToken);

        await using var verificationContext = database.CreateContext();
        var appliedMigrations = await verificationContext.Database.GetAppliedMigrationsAsync(TestContext.Current.CancellationToken);
        var entryCount = await verificationContext.Entries.CountAsync(TestContext.Current.CancellationToken);

        appliedMigrations.Should().NotBeEmpty();
        entryCount.Should().Be(0);
    }

    #pragma warning disable xUnit1051
    [Fact]
    public void DatabaseInitializer_applies_pending_migrations_synchronously()
    {
        using var database = new SqliteTestDatabase(nameof(DatabaseInitializer_applies_pending_migrations_synchronously));
        var initializer = new DatabaseInitializer(database.CreateFactory());

        initializer.Initialize();

        using var verificationContext = database.CreateContext();
        var appliedMigrations = verificationContext.Database.GetAppliedMigrations();
        var entryCount = verificationContext.Entries.Count();

        appliedMigrations.Should().NotBeEmpty();
        entryCount.Should().Be(0);
    }

    [Fact]
    public void SampleDataSeeder_seeds_sample_entries_synchronously_without_duplicates()
    {
        using var database = new SqliteTestDatabase(nameof(SampleDataSeeder_seeds_sample_entries_synchronously_without_duplicates));
        using (var context = database.CreateContext())
        {
            context.Database.Migrate();
        }

        var seeder = new SampleDataSeeder(database.CreateFactory());

        seeder.Seed();
        seeder.Seed();

        using var verificationContext = database.CreateContext();
        verificationContext.Entries.Count().Should().Be(6);
    }

    [Fact]
    public void SampleDataSeeder_skips_acquiring_a_write_lock_when_the_database_is_already_populated()
    {
        using var database = new SqliteTestDatabase(nameof(SampleDataSeeder_skips_acquiring_a_write_lock_when_the_database_is_already_populated));
        using (var context = database.CreateContext())
        {
            context.Database.Migrate();
            context.Entries.Add(PersistenceTestData.CreateEntryEntity(PersistenceTestData.CreateEntryId("99", act: "Act 9", chapter: "Chapter 9", scene: "Scene 9")));
            context.SaveChanges();
        }

        using var blockingConnection = database.CreateConnection();
        blockingConnection.Open();
        using var blockingTransaction = blockingConnection.BeginTransaction(deferred: false);

        var seeder = new SampleDataSeeder(database.CreateFactory());
        var exception = Record.Exception(() => seeder.Seed());

        exception.Should().BeNull();

        using var verificationContext = database.CreateContext();
        verificationContext.Entries.Count().Should().Be(1);
        verificationContext.Paragraphs.Count().Should().Be(0);
        verificationContext.Choices.Count().Should().Be(0);
    }

    [Fact]
    public async Task SampleDataSeeder_allows_competing_initial_seed_attempts_without_startup_failure()
    {
        using var database = new SqliteTestDatabase(nameof(SampleDataSeeder_allows_competing_initial_seed_attempts_without_startup_failure));
        await using (var context = database.CreateContext())
        {
            await context.Database.MigrateAsync(TestContext.Current.CancellationToken);
        }

        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var seedAttempts = Enumerable.Range(0, 2)
            .Select(_ => Task.Run(
                async () =>
                {
                    await start.Task.WaitAsync(TestContext.Current.CancellationToken);
                    new SampleDataSeeder(database.CreateFactory()).Seed();
                },
                TestContext.Current.CancellationToken))
            .ToArray();

        start.TrySetResult();
        var exception = await Record.ExceptionAsync(() => Task.WhenAll(seedAttempts));

        exception.Should().BeNull();

        await using var verificationContext = database.CreateContext();
        (await verificationContext.Entries.CountAsync(TestContext.Current.CancellationToken)).Should().Be(6);
        (await verificationContext.Paragraphs.CountAsync(TestContext.Current.CancellationToken)).Should().Be(10);
        (await verificationContext.Choices.CountAsync(TestContext.Current.CancellationToken)).Should().Be(5);
    }
    #pragma warning restore xUnit1051
}
