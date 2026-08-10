using System.Collections.Immutable;
using Gamebook.Application.Authoring;
using Gamebook.Domain;
using Gamebook.Infrastructure.Persistence;
using Gamebook.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Gamebook.Infrastructure.Tests.Authoring;

public sealed class EfGamebookStoreTests
{
    [Fact]
    public async Task CreateEntryIfAbsent_persists_entries_for_ordered_id_and_all_entry_loading()
    {
        using var database = new SqliteTestDatabase(nameof(CreateEntryIfAbsent_persists_entries_for_ordered_id_and_all_entry_loading));
        await MigrateAsync(database);
        var store = new EfGamebookStore(database.CreateFactory());
        var entries = ImmutableArray.Create(
            CreateEntry("Act 2", "Chapter 1", "Scene 1", "1"),
            CreateEntry("Act 1", "Chapter 2", "Scene 1", "1"),
            CreateEntry("Act 1", "Chapter 1", "Scene 1", "2A"),
            CreateEntry("Act 1", "Chapter 1", "Scene 1", "1"));

        foreach (var entry in entries)
        {
            AssertSuccess(await store.CreateEntryIfAbsent(entry, TestContext.Current.CancellationToken));
        }

        var expected = ImmutableArray.Create(entries[3], entries[2], entries[1], entries[0]);

        Assert.Equal(
            expected.Select(entry => entry.Id).ToImmutableArray(),
            AssertSuccess(await store.GetEntryIds(TestContext.Current.CancellationToken)));
        Assert.Equal(
            expected,
            AssertSuccess(await store.LoadEntries(TestContext.Current.CancellationToken)));
        Assert.Equal(
            entries[2],
            AssertSuccess(await store.LoadEntry(entries[2].Id, TestContext.Current.CancellationToken)));
    }

    [Fact]
    public async Task SaveEntry_replaces_prose_and_preserves_ordered_unicode_children()
    {
        using var database = new SqliteTestDatabase(nameof(SaveEntry_replaces_prose_and_preserves_ordered_unicode_children));
        await MigrateAsync(database);
        var store = new EfGamebookStore(database.CreateFactory());
        var sourceId = CreateEntryId("1");
        var targetA = CreateEntry("2A");
        var targetB = CreateEntry("2B");

        AssertSuccess(await store.CreateEntryIfAbsent(targetA, TestContext.Current.CancellationToken));
        AssertSuccess(await store.CreateEntryIfAbsent(targetB, TestContext.Current.CancellationToken));
        AssertSuccess(await store.SaveEntry(
            new Entry(sourceId, [new Paragraph("Old prose.")], []),
            TestContext.Current.CancellationToken));

        var updated = new Entry(
            sourceId,
            [
                new Paragraph("Первый абзац: шаги гулко звучат в пустом зале."),
                new Paragraph("第二段：灯笼在风中轻轻摇晃。")
            ],
            [
                new Choice("Open the cedar door", targetA.Id),
                new Choice("Follow the silver thread", targetB.Id)
            ]);

        AssertSuccess(await store.SaveEntry(updated, TestContext.Current.CancellationToken));

        Assert.Equal(updated, AssertSuccess(await store.LoadEntry(sourceId, TestContext.Current.CancellationToken)));

        await using var context = database.CreateContext();
        Assert.Equal(2, await context.Paragraphs.CountAsync(TestContext.Current.CancellationToken));
        Assert.Equal(2, await context.Choices.CountAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task SaveEntry_with_missing_target_returns_structured_error_without_replacing_existing_aggregate()
    {
        using var database = new SqliteTestDatabase(nameof(SaveEntry_with_missing_target_returns_structured_error_without_replacing_existing_aggregate));
        await MigrateAsync(database);
        var store = new EfGamebookStore(database.CreateFactory());
        var source = CreateEntry(
            "1",
            paragraphs: [new Paragraph("Persisted prose.")]);
        var missingTarget = CreateEntryId("404");

        AssertSuccess(await store.SaveEntry(source, TestContext.Current.CancellationToken));

        var result = await store.SaveEntry(
            new Entry(
                source.Id,
                [new Paragraph("This must not replace the stored prose.")],
                [new Choice("Go nowhere", missingTarget)]),
            TestContext.Current.CancellationToken);

        var error = AssertFailure(result);

        Assert.Equal(missingTarget, Assert.IsType<EntryDoesNotExist>(error).Id);
        Assert.Equal(source, AssertSuccess(await store.LoadEntry(source.Id, TestContext.Current.CancellationToken)));
    }

    [Fact]
    public async Task CreateEntryIfAbsent_collision_returns_conflict_and_preserves_existing_entry()
    {
        using var database = new SqliteTestDatabase(nameof(CreateEntryIfAbsent_collision_returns_conflict_and_preserves_existing_entry));
        await MigrateAsync(database);
        var store = new EfGamebookStore(database.CreateFactory());
        var existing = CreateEntry(
            "7C",
            paragraphs: [new Paragraph("Existing prose must survive.")]);
        var placeholder = CreateEntry("7C");

        AssertSuccess(await store.SaveEntry(existing, TestContext.Current.CancellationToken));

        var result = await store.CreateEntryIfAbsent(placeholder, TestContext.Current.CancellationToken);

        Assert.Equal(existing.Id, Assert.IsType<EntryAlreadyExists>(AssertFailure(result)).Id);
        Assert.Equal(existing, AssertSuccess(await store.LoadEntry(existing.Id, TestContext.Current.CancellationToken)));
    }

    [Fact]
    public async Task DeleteEntry_returns_inbound_references_in_stable_order_and_preserves_target()
    {
        using var database = new SqliteTestDatabase(nameof(DeleteEntry_returns_inbound_references_in_stable_order_and_preserves_target));
        await MigrateAsync(database);
        var store = new EfGamebookStore(database.CreateFactory());
        var target = CreateEntry("4A");
        var firstSource = CreateEntry("1");
        var secondSource = CreateEntry("2A");

        AssertSuccess(await store.CreateEntryIfAbsent(target, TestContext.Current.CancellationToken));
        AssertSuccess(await store.SaveEntry(
            new Entry(
                secondSource.Id,
                [],
                [new Choice("Later source", target.Id)]),
            TestContext.Current.CancellationToken));
        AssertSuccess(await store.SaveEntry(
            new Entry(
                firstSource.Id,
                [],
                [
                    new Choice("First source first choice", target.Id),
                    new Choice("First source second choice", target.Id)
                ]),
            TestContext.Current.CancellationToken));

        var result = await store.DeleteEntry(target.Id, TestContext.Current.CancellationToken);

        var error = Assert.IsType<EntryHasInboundReferences>(AssertFailure(result));
        Assert.Equal(target.Id, error.Id);
        Assert.Equal(
            ImmutableArray.Create(
                new EntryReference(firstSource.Id, "First source first choice"),
                new EntryReference(firstSource.Id, "First source second choice"),
                new EntryReference(secondSource.Id, "Later source")),
            error.References);
        Assert.Equal(target, AssertSuccess(await store.LoadEntry(target.Id, TestContext.Current.CancellationToken)));
    }

    [Fact]
    public async Task DeleteEntry_returns_configured_start_error_and_preserves_entry()
    {
        using var database = new SqliteTestDatabase(nameof(DeleteEntry_returns_configured_start_error_and_preserves_entry));
        await MigrateAsync(database);
        var store = new EfGamebookStore(database.CreateFactory());
        var start = CreateEntry("Start");

        AssertSuccess(await store.CreateEntryIfAbsent(start, TestContext.Current.CancellationToken));
        await using (var context = database.CreateContext())
        {
            context.GamebookConfiguration.Add(new GamebookConfigurationEntity
            {
                StartAct = start.Id.Act.Value,
                StartChapter = start.Id.Chapter.Value,
                StartScene = start.Id.Scene.Value,
                StartEntryCode = start.Id.Code.Value
            });
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        var result = await store.DeleteEntry(start.Id, TestContext.Current.CancellationToken);

        Assert.Equal(start.Id, Assert.IsType<EntryIsConfiguredStart>(AssertFailure(result)).Id);
        Assert.Equal(start, AssertSuccess(await store.LoadEntry(start.Id, TestContext.Current.CancellationToken)));
    }

    [Fact]
    public async Task DeleteEntry_removes_an_unreferenced_entry_and_its_children()
    {
        using var database = new SqliteTestDatabase(nameof(DeleteEntry_removes_an_unreferenced_entry_and_its_children));
        await MigrateAsync(database);
        var store = new EfGamebookStore(database.CreateFactory());
        var entry = CreateEntry(
            "3",
            paragraphs: [new Paragraph("This entry can be deleted.")]);

        AssertSuccess(await store.SaveEntry(entry, TestContext.Current.CancellationToken));

        AssertSuccess(await store.DeleteEntry(entry.Id, TestContext.Current.CancellationToken));

        Assert.Equal(entry.Id, Assert.IsType<EntryDoesNotExist>(
            AssertFailure(await store.LoadEntry(entry.Id, TestContext.Current.CancellationToken))).Id);
        await using var context = database.CreateContext();
        Assert.Equal(0, await context.Paragraphs.CountAsync(TestContext.Current.CancellationToken));
        Assert.Equal(0, await context.Choices.CountAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task SaveEntry_rolls_back_child_replacement_when_provider_rejects_child_write()
    {
        using var database = new SqliteTestDatabase(nameof(SaveEntry_rolls_back_child_replacement_when_provider_rejects_child_write));
        await MigrateAsync(database);
        var normalStore = new EfGamebookStore(database.CreateFactory());
        var target = CreateEntry("Target");
        var original = CreateEntry(
            "1",
            paragraphs: [new Paragraph("Persisted before the failed update.")],
            choices: [new Choice("Keep this choice", target.Id)]);

        AssertSuccess(await normalStore.CreateEntryIfAbsent(target, TestContext.Current.CancellationToken));
        AssertSuccess(await normalStore.SaveEntry(original, TestContext.Current.CancellationToken));

        var options = new DbContextOptionsBuilder<GamebookDbContext>()
            .UseSqlite(database.ConnectionString)
            .AddInterceptors(new MissingTargetChoiceInterceptor())
            .Options;
        var store = new EfGamebookStore(new TestDbContextFactory(options));

        var result = await store.SaveEntry(
            CreateEntry(
                "1",
                paragraphs: [new Paragraph("This replacement must roll back.")],
                choices: [new Choice("A changed choice", target.Id)]),
            TestContext.Current.CancellationToken);

        Assert.IsType<EditorDatabaseFailure>(AssertFailure(result));
        Assert.Equal(original, AssertSuccess(await normalStore.LoadEntry(original.Id, TestContext.Current.CancellationToken)));
    }

    [Fact]
    public async Task LoadEntry_returns_database_failure_for_provider_open_error()
    {
        var missingDatabasePath = Path.Combine(
            AppContext.BaseDirectory,
            "MissingAuthoringStorePath",
            Guid.NewGuid().ToString("N"),
            "gamebook.db");
        var options = new DbContextOptionsBuilder<GamebookDbContext>()
            .UseSqlite($"Data Source={missingDatabasePath};Foreign Keys=True;Pooling=False")
            .Options;
        var store = new EfGamebookStore(new TestDbContextFactory(options));

        var result = await store.LoadEntry(CreateEntryId("1"), TestContext.Current.CancellationToken);

        Assert.IsType<EditorDatabaseFailure>(AssertFailure(result));
    }

    private static async Task MigrateAsync(SqliteTestDatabase database)
    {
        await using var context = database.CreateContext();
        await context.Database.MigrateAsync(TestContext.Current.CancellationToken);
    }

    private static Entry CreateEntry(
        string code,
        ImmutableArray<Paragraph> paragraphs = default,
        ImmutableArray<Choice> choices = default) =>
        CreateEntry("Act 1", "Chapter 1", "Scene 1", code, paragraphs, choices);

    private static Entry CreateEntry(
        string act,
        string chapter,
        string scene,
        string code,
        ImmutableArray<Paragraph> paragraphs = default,
        ImmutableArray<Choice> choices = default) =>
        new(
            CreateEntryId(act, chapter, scene, code),
            paragraphs.IsDefault ? [] : paragraphs,
            choices.IsDefault ? [] : choices);

    private static EntryId CreateEntryId(string code) =>
        CreateEntryId("Act 1", "Chapter 1", "Scene 1", code);

    private static EntryId CreateEntryId(string act, string chapter, string scene, string code) =>
        new(new ActId(act), new ChapterId(chapter), new SceneId(scene), new EntryCode(code));

    private static T AssertSuccess<T>(Result<T, EditorError> result) =>
        result.Match(
            onSuccess: static value => value,
            onFailure: error => throw new Xunit.Sdk.XunitException(
                $"Expected success but received {error.GetType().Name}."));

    private static EditorError AssertFailure<T>(Result<T, EditorError> result) =>
        result.Match(
            onSuccess: _ => throw new Xunit.Sdk.XunitException("Expected failure but received success."),
            onFailure: static error => error);

    private sealed class MissingTargetChoiceInterceptor : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            var choice = eventData.Context?
                .ChangeTracker
                .Entries<ChoiceEntity>()
                .FirstOrDefault(entry => entry.State == EntityState.Added);

            if (choice is not null)
            {
                choice.Entity.TargetEntryCode = "Missing";
            }

            return ValueTask.FromResult(result);
        }
    }
}
