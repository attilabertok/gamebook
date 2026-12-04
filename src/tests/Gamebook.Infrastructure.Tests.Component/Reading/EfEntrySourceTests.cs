using System.Collections.Immutable;
using FluentAssertions;
using Gamebook.Domain.Entries;
using Gamebook.Domain.Errors;
using Gamebook.Infrastructure.BookFiles.Startup;
using Gamebook.Infrastructure.BookFiles.Upgrades;
using Gamebook.Infrastructure.Persistence;
using Gamebook.Infrastructure.Persistence.Entities;
using Gamebook.Infrastructure.Reading;
using Gamebook.Infrastructure.Tests.Component.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Gamebook.Infrastructure.Tests.Component.Reading;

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
                PersistenceTestData.CreateEntryEntity(PersistenceTestData.CreateEntryId("1")),
                PersistenceTestData.CreateEntryEntity(PersistenceTestData.CreateEntryId("2A")),
                PersistenceTestData.CreateEntryEntity(PersistenceTestData.CreateEntryId("2B")));
            context.Paragraphs.AddRange(
                new ParagraphEntity
                {
                    Act = "Act 1",
                    Chapter = "Chapter 1",
                    Scene = "Scene 1",
                    EntryCode = "1",
                    Ordinal = 2,
                    Text = "第二段：灯笼在风中轻轻摇晃。",
                },
                new ParagraphEntity
                {
                    Act = "Act 1",
                    Chapter = "Chapter 1",
                    Scene = "Scene 1",
                    EntryCode = "1",
                    Ordinal = 1,
                    Text = "Первый абзац: шаги гулко звучат в пустом зале.",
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
                    TargetEntryCode = "2B",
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
                    TargetEntryCode = "2A",
                });

            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        var source = new EfEntrySource(database.CreateFactory());

        var result = await source.LoadEntry(
            PersistenceTestData.CreateEntryId("1"),
            TestContext.Current.CancellationToken);

        var entry = PersistenceTestData.UnwrapSuccess(result);

        entry.Should().Be(new Entry(
                PersistenceTestData.CreateEntryId("1"),
                [
                    new Paragraph("Первый абзац: шаги гулко звучат в пустом зале."),
                    new Paragraph("第二段：灯笼在风中轻轻摇晃。")
                ],
                [
                    new Choice("Open the cedar door", PersistenceTestData.CreateEntryId("2A")),
                    new Choice("Follow the silver thread", PersistenceTestData.CreateEntryId("2B"))
                ]));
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
        var missingId = PersistenceTestData.CreateEntryId("404", act: "Act 9", chapter: "Chapter 9", scene: "Scene 9");

        var result = await source.LoadEntry(missingId, TestContext.Current.CancellationToken);

        var error = PersistenceTestData.UnwrapFailure(result);

        error.Should().Be(new EntryNotFound(missingId));
    }

    [Fact]
    public async Task GetEntryIds_returns_ordered_ids_including_alphanumeric_codes()
    {
        using var database = new SqliteTestDatabase(nameof(GetEntryIds_returns_ordered_ids_including_alphanumeric_codes));

        await using (var context = database.CreateContext())
        {
            await context.Database.MigrateAsync(TestContext.Current.CancellationToken);

            context.Entries.AddRange(
                PersistenceTestData.CreateEntryEntity(PersistenceTestData.CreateEntryId("3", chapter: "Chapter 2")),
                PersistenceTestData.CreateEntryEntity(PersistenceTestData.CreateEntryId("4A")),
                PersistenceTestData.CreateEntryEntity(PersistenceTestData.CreateEntryId("1")),
                PersistenceTestData.CreateEntryEntity(PersistenceTestData.CreateEntryId("2B")),
                PersistenceTestData.CreateEntryEntity(PersistenceTestData.CreateEntryId("2A")),
                PersistenceTestData.CreateEntryEntity(PersistenceTestData.CreateEntryId("1", act: "Act 2")));

            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        var source = new EfEntrySource(database.CreateFactory());

        var result = await source.GetEntryIds(TestContext.Current.CancellationToken);

        var ids = PersistenceTestData.UnwrapSuccess(result);

        ids.Should().Equal([
                PersistenceTestData.CreateEntryId("1"),
                PersistenceTestData.CreateEntryId("2A"),
                PersistenceTestData.CreateEntryId("2B"),
                PersistenceTestData.CreateEntryId("4A"),
                PersistenceTestData.CreateEntryId("3", chapter: "Chapter 2"),
                PersistenceTestData.CreateEntryId("1", act: "Act 2")
            ]);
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

        error.Should().BeOfType<DatabaseFailure>();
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

        ids.Should().Equal([
                CreateSeededEntryId("1"),
                CreateSeededEntryId("2A"),
                CreateSeededEntryId("2B"),
                CreateSeededEntryId("3"),
                CreateSeededEntryId("4A"),
                CreateSeededEntryId("4B")
            ]);
        opening.Choices.Select(choice => choice.Target).ToImmutableArray().Should().Equal([CreateSeededEntryId("2A"), CreateSeededEntryId("2B")]);
        cedarDoor.Choices.Select(choice => choice.Target).ToImmutableArray().Should().Equal([CreateSeededEntryId("3"), CreateSeededEntryId("4A")]);
        silverThread.Choices.Select(choice => choice.Target).ToImmutableArray().Should().Equal([CreateSeededEntryId("4B")]);
        endingThree.Choices.Should().BeEmpty();
        endingFourA.Choices.Should().BeEmpty();
        endingFourB.Choices.Should().BeEmpty();

        await using var context = database.CreateContext();
        (await context.Entries.CountAsync(TestContext.Current.CancellationToken)).Should().Be(6);
        (await context.Choices.CountAsync(TestContext.Current.CancellationToken)).Should().Be(5);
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
            context.Entries.Add(PersistenceTestData.CreateEntryEntity(PersistenceTestData.CreateEntryId("1")));
            context.Paragraphs.Add(
                new ParagraphEntity
                {
                    Act = "Act 1",
                    Chapter = "Chapter 1",
                    Scene = "Scene 1",
                    EntryCode = "1",
                    Ordinal = 1,
                    Text = "A custom beginning that must stay untouched.",
                });

            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await seeder.Seed(TestContext.Current.CancellationToken);

        var source = new EfEntrySource(database.CreateFactory());
        var ids = PersistenceTestData.UnwrapSuccess(
            await source.GetEntryIds(TestContext.Current.CancellationToken));
        var customEntry = PersistenceTestData.UnwrapSuccess(
            await source.LoadEntry(customEntryId, TestContext.Current.CancellationToken));

        ids.Should().Equal([customEntryId]);
        customEntry.Should().Be(new Entry(
                customEntryId,
                [new Paragraph("A custom beginning that must stay untouched.")],
                []));

        await using var verificationContext = database.CreateContext();
        (await verificationContext.Entries.CountAsync(TestContext.Current.CancellationToken)).Should().Be(1);
        (await verificationContext.Paragraphs.CountAsync(TestContext.Current.CancellationToken)).Should().Be(1);
        (await verificationContext.Choices.CountAsync(TestContext.Current.CancellationToken)).Should().Be(0);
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
            context.Entries.Add(PersistenceTestData.CreateEntryEntity(PersistenceTestData.CreateEntryId("99", act: "Act 9", chapter: "Chapter 9", scene: "Scene 9")));
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var blockingConnection = database.CreateConnection();
        await blockingConnection.OpenAsync(TestContext.Current.CancellationToken);
        using var blockingTransaction = blockingConnection.BeginTransaction(deferred: false);

        var exception = await Record.ExceptionAsync(() => seeder.Seed(TestContext.Current.CancellationToken));

        exception.Should().BeNull();

        await using var verificationContext = database.CreateContext();
        (await verificationContext.Entries.CountAsync(TestContext.Current.CancellationToken)).Should().Be(1);
        (await verificationContext.Paragraphs.CountAsync(TestContext.Current.CancellationToken)).Should().Be(0);
        (await verificationContext.Choices.CountAsync(TestContext.Current.CancellationToken)).Should().Be(0);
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

        exception.Should().BeNull();

        await using var context = database.CreateContext();
        (await context.Entries.CountAsync(TestContext.Current.CancellationToken)).Should().Be(6);
        (await context.Paragraphs.CountAsync(TestContext.Current.CancellationToken)).Should().Be(10);
        (await context.Choices.CountAsync(TestContext.Current.CancellationToken)).Should().Be(5);
    }

    private static EntryId CreateSeededEntryId(string code) =>
        PersistenceTestData.CreateEntryId(code);
}
