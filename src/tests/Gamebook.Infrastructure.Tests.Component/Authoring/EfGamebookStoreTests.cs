using System.Collections.Immutable;
using FluentAssertions;
using Gamebook.Application.Authoring.Characters;
using Gamebook.Application.Authoring.Entries;
using Gamebook.Application.Authoring.Errors;
using Gamebook.Domain.Characters;
using Gamebook.Domain.Entries;
using Gamebook.Domain.Foundation;
using Gamebook.Infrastructure.Authoring;
using Gamebook.Infrastructure.Persistence;
using Gamebook.Infrastructure.Persistence.Entities;
using Gamebook.Infrastructure.Tests.Component.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Gamebook.Infrastructure.Tests.Component.Authoring;

public sealed class EfGamebookStoreTests
{
    [Fact]
    public async Task CreateEntryIfAbsent_persists_entries_for_ordered_id_and_all_entry_loading()
    {
        using var database = new SqliteTestDatabase(nameof(CreateEntryIfAbsent_persists_entries_for_ordered_id_and_all_entry_loading));
        await MigrateAsync(database);
        var store = new EfGamebookStore(database.CreateFactory());
        var entries = ImmutableArray.Create(
            CreateEntry(PersistenceTestData.CreateEntryId("1", act: "Act 2")),
            CreateEntry(PersistenceTestData.CreateEntryId("1", chapter: "Chapter 2")),
            CreateEntry(PersistenceTestData.CreateEntryId("2A")),
            CreateEntry(PersistenceTestData.CreateEntryId("1")));

        foreach (var entry in entries)
        {
            AssertSuccess(await store.CreateEntryIfAbsent(entry, TestContext.Current.CancellationToken));
        }

        var expected = ImmutableArray.Create(entries[3], entries[2], entries[1], entries[0]);

        AssertSuccess(await store.GetEntryIds(TestContext.Current.CancellationToken))
            .Should().Equal([.. expected.Select(entry => entry.Id)]);
        AssertSuccess(await store.LoadEntries(TestContext.Current.CancellationToken))
            .Should().Equal(expected);
        AssertSuccess(await store.LoadEntry(entries[2].Id, TestContext.Current.CancellationToken))
            .Should().Be(entries[2]);
    }

    [Fact]
    public async Task SaveEntry_replaces_prose_and_preserves_ordered_unicode_children()
    {
        using var database = new SqliteTestDatabase(nameof(SaveEntry_replaces_prose_and_preserves_ordered_unicode_children));
        await MigrateAsync(database);
        var store = new EfGamebookStore(database.CreateFactory());
        var sourceId = PersistenceTestData.CreateEntryId("1");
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

        AssertSuccess(await store.LoadEntry(sourceId, TestContext.Current.CancellationToken)).Should().Be(updated);

        await using var context = database.CreateContext();
        (await context.Paragraphs.CountAsync(TestContext.Current.CancellationToken)).Should().Be(2);
        (await context.Choices.CountAsync(TestContext.Current.CancellationToken)).Should().Be(2);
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
        var missingTarget = PersistenceTestData.CreateEntryId("404");

        AssertSuccess(await store.SaveEntry(source, TestContext.Current.CancellationToken));

        var result = await store.SaveEntry(
            new Entry(
                source.Id,
                [new Paragraph("This must not replace the stored prose.")],
                [new Choice("Go nowhere", missingTarget)]),
            TestContext.Current.CancellationToken);

        var error = AssertFailure(result);

        error.Should().BeOfType<EntryDoesNotExist>().Which.Id.Should().Be(missingTarget);
        AssertSuccess(await store.LoadEntry(source.Id, TestContext.Current.CancellationToken)).Should().Be(source);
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

        AssertFailure(result).Should().BeOfType<EntryAlreadyExists>().Which.Id.Should().Be(existing.Id);
        AssertSuccess(await store.LoadEntry(existing.Id, TestContext.Current.CancellationToken)).Should().Be(existing);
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

        var error = AssertFailure(result).Should().BeOfType<EntryHasInboundReferences>().Which;
        error.Id.Should().Be(target.Id);
        error.References.Should().Equal(
            [
                new EntryReference(firstSource.Id, "First source first choice"),
                new EntryReference(firstSource.Id, "First source second choice"),
                new EntryReference(secondSource.Id, "Later source")
            ]);
        AssertSuccess(await store.LoadEntry(target.Id, TestContext.Current.CancellationToken)).Should().Be(target);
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
                StartEntryCode = start.Id.Code.Value,
            });
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        var result = await store.DeleteEntry(start.Id, TestContext.Current.CancellationToken);

        AssertFailure(result).Should().BeOfType<EntryIsConfiguredStart>().Which.Id.Should().Be(start.Id);
        AssertSuccess(await store.LoadEntry(start.Id, TestContext.Current.CancellationToken)).Should().Be(start);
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

        AssertFailure(await store.LoadEntry(entry.Id, TestContext.Current.CancellationToken))
            .Should().BeOfType<EntryDoesNotExist>().Which.Id.Should().Be(entry.Id);
        await using var context = database.CreateContext();
        (await context.Paragraphs.CountAsync(TestContext.Current.CancellationToken)).Should().Be(0);
        (await context.Choices.CountAsync(TestContext.Current.CancellationToken)).Should().Be(0);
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

        AssertFailure(result).Should().BeOfType<EditorDatabaseFailure>();
        AssertSuccess(await normalStore.LoadEntry(original.Id, TestContext.Current.CancellationToken)).Should().Be(original);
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

        var result = await store.LoadEntry(PersistenceTestData.CreateEntryId("1"), TestContext.Current.CancellationToken);

        AssertFailure(result).Should().BeOfType<EditorDatabaseFailure>();
    }

    [Fact]
    public async Task Characters_round_trip_ordered_by_name_and_reject_case_insensitive_duplicates()
    {
        using var database = new SqliteTestDatabase(nameof(Characters_round_trip_ordered_by_name_and_reject_case_insensitive_duplicates));
        await MigrateAsync(database);
        var store = new EfGamebookStore(database.CreateFactory());

        AssertSuccess(await store.AddCharacter(CreateCharacter("Bob", "#00FF00"), TestContext.Current.CancellationToken));
        AssertSuccess(await store.AddCharacter(CreateCharacter("Ann", "#FF0000"), TestContext.Current.CancellationToken));
        var duplicate = await store.AddCharacter(CreateCharacter("ANN", "#000000"), TestContext.Current.CancellationToken);

        AssertFailure(duplicate).Should().Be(new CharacterAlreadyExists(CreateName("ann")));
        AssertSuccess(await store.LoadCharacters(TestContext.Current.CancellationToken))
            .Should().Equal(CreateCharacter("Ann", "#FF0000"), CreateCharacter("Bob", "#00FF00"));
        await using var context = database.CreateContext();
        (await context.Characters.OrderBy(character => character.Name).Select(character => character.NameColor).ToListAsync(TestContext.Current.CancellationToken))
            .Should().Equal("#FF0000", "#00FF00");
    }

    [Fact]
    public async Task SetCharacterColor_persists_and_reports_unknown_character()
    {
        using var database = new SqliteTestDatabase(nameof(SetCharacterColor_persists_and_reports_unknown_character));
        await MigrateAsync(database);
        var store = new EfGamebookStore(database.CreateFactory());
        AssertSuccess(await store.AddCharacter(CreateCharacter("Ann", "#FF0000"), TestContext.Current.CancellationToken));

        AssertSuccess(await store.SetCharacterColor(CreateName("ann"), NameColor.FromRgb(1, 2, 3), TestContext.Current.CancellationToken));
        var missing = await store.SetCharacterColor(CreateName("Zed"), NameColor.Default, TestContext.Current.CancellationToken);

        AssertSuccess(await store.LoadCharacters(TestContext.Current.CancellationToken))
            .Should().Equal(CreateCharacter("Ann", "#010203"));
        AssertFailure(missing).Should().Be(new CharacterDoesNotExist(CreateName("Zed")));
    }

    [Fact]
    public async Task RenameCharacter_rewrites_speaker_tags_in_one_transaction_and_returns_line_count()
    {
        using var database = new SqliteTestDatabase(nameof(RenameCharacter_rewrites_speaker_tags_in_one_transaction_and_returns_line_count));
        await MigrateAsync(database);
        var store = new EfGamebookStore(database.CreateFactory());
        var first = CreateEntry("1", [new Paragraph("[Ann]: a\n[Bob]: b"), new Paragraph("Plain [Ann]: not a tag")]);
        var second = CreateEntry("2", [new Paragraph("[ann]: c")]);
        AssertSuccess(await store.CreateEntryIfAbsent(first, TestContext.Current.CancellationToken));
        AssertSuccess(await store.CreateEntryIfAbsent(second, TestContext.Current.CancellationToken));
        AssertSuccess(await store.AddCharacter(CreateCharacter("Ann", "#FF0000"), TestContext.Current.CancellationToken));

        var count = AssertSuccess(await store.RenameCharacter(new CharacterReferenceRename(CreateName("Ann"), CreateName("Anna")), TestContext.Current.CancellationToken));

        count.Should().Be(2);
        AssertSuccess(await store.LoadCharacters(TestContext.Current.CancellationToken))
            .Should().Equal(CreateCharacter("Anna", "#FF0000"));
        AssertSuccess(await store.LoadEntry(first.Id, TestContext.Current.CancellationToken)).Paragraphs
            .Select(paragraph => paragraph.Text).Should().Equal("[Anna]: a\n[Bob]: b", "Plain [Ann]: not a tag");
        AssertSuccess(await store.LoadEntry(second.Id, TestContext.Current.CancellationToken)).Paragraphs
            .Select(paragraph => paragraph.Text).Should().Equal("[Anna]: c");
    }

    [Fact]
    public async Task RenameCharacter_updates_inline_mentions_and_preserves_literal_escapes()
    {
        using var database = new SqliteTestDatabase(nameof(RenameCharacter_updates_inline_mentions_and_preserves_literal_escapes));
        await MigrateAsync(database);
        var store = new EfGamebookStore(database.CreateFactory());
        var entry = CreateEntry("1", [new Paragraph("[Ann]: Hello. Find @[ann]. Ann @@[Ann].")]);
        AssertSuccess(await store.CreateEntryIfAbsent(entry, TestContext.Current.CancellationToken));
        AssertSuccess(await store.AddCharacter(CreateCharacter("Ann", "#FF0000"), TestContext.Current.CancellationToken));

        var count = AssertSuccess(await store.RenameCharacter(new CharacterReferenceRename(CreateName("Ann"), CreateName("Anna")), TestContext.Current.CancellationToken));

        count.Should().Be(2);
        AssertSuccess(await store.LoadEntry(entry.Id, TestContext.Current.CancellationToken)).Paragraphs[0].Text.Should().Be("[Anna]: Hello. Find @[Anna]. Ann @@[Ann].");
    }

    [Theory]
    [InlineData(MentionSyntax.Aliases, 1, "@[Anna](captain) @@[Ann] @[Bob](friend) @[Ann](open")]
    [InlineData(MentionSyntax.Legacy, 2, "@[Anna](captain) @@[Ann] @[Bob](friend) @[Anna](open")]
    public async Task RenameCharacter_uses_the_requested_mention_syntax_for_saved_paragraphs(
        MentionSyntax syntax,
        int expectedCount,
        string expectedText)
    {
        using var database = new SqliteTestDatabase(nameof(RenameCharacter_uses_the_requested_mention_syntax_for_saved_paragraphs) + syntax);
        await MigrateAsync(database);
        var store = new EfGamebookStore(database.CreateFactory());
        var entry = CreateEntry("1", [new Paragraph("@[Ann](captain) @@[Ann] @[Bob](friend) @[Ann](open")]);
        AssertSuccess(await store.CreateEntryIfAbsent(entry, TestContext.Current.CancellationToken));
        AssertSuccess(await store.AddCharacter(CreateCharacter("Ann", "#FF0000"), TestContext.Current.CancellationToken));

        var count = AssertSuccess(await store.RenameCharacter(
            new CharacterReferenceRename(CreateName("Ann"), CreateName("Anna"), syntax),
            TestContext.Current.CancellationToken));

        count.Should().Be(expectedCount);
        AssertSuccess(await store.LoadEntry(entry.Id, TestContext.Current.CancellationToken))
            .Paragraphs[0].Text.Should().Be(expectedText);
    }

    [Fact]
    public async Task RenameCharacter_does_not_rewrite_a_nested_target_inside_a_malformed_multiline_alias()
    {
        using var database = new SqliteTestDatabase(nameof(RenameCharacter_does_not_rewrite_a_nested_target_inside_a_malformed_multiline_alias));
        await MigrateAsync(database);
        var store = new EfGamebookStore(database.CreateFactory());
        const string text = "@[Bob](open\n\n@[Ann](nested))";
        var entry = CreateEntry("1", [new Paragraph(text)]);
        AssertSuccess(await store.CreateEntryIfAbsent(entry, TestContext.Current.CancellationToken));
        AssertSuccess(await store.AddCharacter(CreateCharacter("Ann", "#FF0000"), TestContext.Current.CancellationToken));

        var count = AssertSuccess(await store.RenameCharacter(
            new CharacterReferenceRename(CreateName("Ann"), CreateName("Anna"), MentionSyntax.Aliases),
            TestContext.Current.CancellationToken));

        count.Should().Be(0);
        AssertSuccess(await store.LoadEntry(entry.Id, TestContext.Current.CancellationToken))
            .Paragraphs[0].Text.Should().Be(text);
    }

    [Fact]
    public async Task RenameCharacter_onto_existing_name_fails_without_touching_paragraphs()
    {
        using var database = new SqliteTestDatabase(nameof(RenameCharacter_onto_existing_name_fails_without_touching_paragraphs));
        await MigrateAsync(database);
        var store = new EfGamebookStore(database.CreateFactory());
        var entry = CreateEntry("1", [new Paragraph("[Ann]: a")]);
        AssertSuccess(await store.CreateEntryIfAbsent(entry, TestContext.Current.CancellationToken));
        AssertSuccess(await store.AddCharacter(CreateCharacter("Ann", "#FF0000"), TestContext.Current.CancellationToken));
        AssertSuccess(await store.AddCharacter(CreateCharacter("Bob", "#00FF00"), TestContext.Current.CancellationToken));

        var result = await store.RenameCharacter(new CharacterReferenceRename(CreateName("Ann"), CreateName("BOB")), TestContext.Current.CancellationToken);

        AssertFailure(result).Should().Be(new CharacterAlreadyExists(CreateName("BOB")));
        AssertSuccess(await store.LoadEntry(entry.Id, TestContext.Current.CancellationToken)).Should().Be(entry);
        AssertSuccess(await store.LoadCharacters(TestContext.Current.CancellationToken)).Should().HaveCount(2);
    }

    [Fact]
    public async Task RenameCharacter_allows_case_only_change_and_reports_unknown_character()
    {
        using var database = new SqliteTestDatabase(nameof(RenameCharacter_allows_case_only_change_and_reports_unknown_character));
        await MigrateAsync(database);
        var store = new EfGamebookStore(database.CreateFactory());
        var entry = CreateEntry("1", [new Paragraph("[ann]: a")]);
        AssertSuccess(await store.CreateEntryIfAbsent(entry, TestContext.Current.CancellationToken));
        AssertSuccess(await store.AddCharacter(CreateCharacter("ann", "#FF0000"), TestContext.Current.CancellationToken));

        var count = AssertSuccess(await store.RenameCharacter(new CharacterReferenceRename(CreateName("ann"), CreateName("Ann")), TestContext.Current.CancellationToken));
        var missing = await store.RenameCharacter(new CharacterReferenceRename(CreateName("Zed"), CreateName("Zoe")), TestContext.Current.CancellationToken);

        count.Should().Be(1);
        AssertSuccess(await store.LoadCharacters(TestContext.Current.CancellationToken))
            .Single().Name.Value.Should().Be("Ann");
        AssertSuccess(await store.LoadEntry(entry.Id, TestContext.Current.CancellationToken)).Paragraphs[0].Text
            .Should().Be("[Ann]: a");
        AssertFailure(missing).Should().Be(new CharacterDoesNotExist(CreateName("Zed")));
    }

    [Fact]
    public async Task RenameCharacter_that_overflows_paragraph_limit_fails_and_changes_nothing()
    {
        using var database = new SqliteTestDatabase(nameof(RenameCharacter_that_overflows_paragraph_limit_fails_and_changes_nothing));
        await MigrateAsync(database);
        var store = new EfGamebookStore(database.CreateFactory());
        var small = CreateEntry("1", [new Paragraph("[Ann]: a")]);
        var nearLimit = CreateEntry("2", [new Paragraph("[Ann]: " + new string('x', 3985))]);
        AssertSuccess(await store.CreateEntryIfAbsent(small, TestContext.Current.CancellationToken));
        AssertSuccess(await store.CreateEntryIfAbsent(nearLimit, TestContext.Current.CancellationToken));
        AssertSuccess(await store.AddCharacter(CreateCharacter("Ann", "#FF0000"), TestContext.Current.CancellationToken));

        var result = await store.RenameCharacter(new CharacterReferenceRename(CreateName("Ann"), CreateName(new string('N', 30))), TestContext.Current.CancellationToken);

        AssertFailure(result).Should().BeOfType<InvalidCharacter>().Which.Message.Should().Contain("Act 1/Chapter 1/Scene 1/2");
        AssertSuccess(await store.LoadEntry(small.Id, TestContext.Current.CancellationToken)).Should().Be(small);
        AssertSuccess(await store.LoadEntry(nearLimit.Id, TestContext.Current.CancellationToken)).Should().Be(nearLimit);
        AssertSuccess(await store.LoadCharacters(TestContext.Current.CancellationToken))
            .Single().Name.Value.Should().Be("Ann");
    }

    [Fact]
    public async Task RenameCharacter_rolls_back_saved_paragraphs_when_provider_fails_before_character_update()
    {
        using var database = new SqliteTestDatabase(nameof(RenameCharacter_rolls_back_saved_paragraphs_when_provider_fails_before_character_update));
        await MigrateAsync(database);
        var normalStore = new EfGamebookStore(database.CreateFactory());
        var entry = CreateEntry("1", [new Paragraph("[Ann]: hello")]);
        AssertSuccess(await normalStore.CreateEntryIfAbsent(entry, TestContext.Current.CancellationToken));
        AssertSuccess(await normalStore.AddCharacter(CreateCharacter("Ann", "#FF0000"), TestContext.Current.CancellationToken));
        var interceptor = new AfterParagraphSaveInterceptor(() => throw new SqliteException("Controlled failure", 5));
        var store = CreateInterceptedStore(database, interceptor);

        var result = await store.RenameCharacter(
            new CharacterReferenceRename(CreateName("Ann"), CreateName("Anna")),
            TestContext.Current.CancellationToken);

        AssertFailure(result).Should().BeOfType<EditorDatabaseFailure>();
        interceptor.SavedParagraph.Should().Be("[Anna]: hello");
        interceptor.CharacterAtBoundary.Should().Be("Ann");
        var verificationStore = new EfGamebookStore(database.CreateFactory());
        AssertSuccess(await verificationStore.LoadEntry(entry.Id, TestContext.Current.CancellationToken)).Should().Be(entry);
        AssertSuccess(await verificationStore.LoadCharacters(TestContext.Current.CancellationToken))
            .Should().Equal(CreateCharacter("Ann", "#FF0000"));
    }

    [Fact]
    public async Task RenameCharacter_rolls_back_saved_paragraphs_when_cancelled_before_character_update()
    {
        using var database = new SqliteTestDatabase(nameof(RenameCharacter_rolls_back_saved_paragraphs_when_cancelled_before_character_update));
        await MigrateAsync(database);
        var normalStore = new EfGamebookStore(database.CreateFactory());
        var entry = CreateEntry("1", [new Paragraph("[Ann]: hello")]);
        AssertSuccess(await normalStore.CreateEntryIfAbsent(entry, TestContext.Current.CancellationToken));
        AssertSuccess(await normalStore.AddCharacter(CreateCharacter("Ann", "#FF0000"), TestContext.Current.CancellationToken));
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var interceptor = new AfterParagraphSaveInterceptor(cancellation.Cancel);
        var store = CreateInterceptedStore(database, interceptor);

        var act = async () => await store.RenameCharacter(
            new CharacterReferenceRename(CreateName("Ann"), CreateName("Anna")),
            cancellation.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
        interceptor.SavedParagraph.Should().Be("[Anna]: hello");
        interceptor.CharacterAtBoundary.Should().Be("Ann");
        var verificationStore = new EfGamebookStore(database.CreateFactory());
        AssertSuccess(await verificationStore.LoadEntry(entry.Id, TestContext.Current.CancellationToken)).Should().Be(entry);
        AssertSuccess(await verificationStore.LoadCharacters(TestContext.Current.CancellationToken))
            .Should().Equal(CreateCharacter("Ann", "#FF0000"));
    }

    [Fact]
    public async Task DeleteCharacter_removes_row_keeps_paragraph_text_and_returns_line_count()
    {
        using var database = new SqliteTestDatabase(nameof(DeleteCharacter_removes_row_keeps_paragraph_text_and_returns_line_count));
        await MigrateAsync(database);
        var store = new EfGamebookStore(database.CreateFactory());
        var entry = CreateEntry("1", [new Paragraph("[Ann]: a\n[Ann]: b\n[Bob]: c")]);
        AssertSuccess(await store.CreateEntryIfAbsent(entry, TestContext.Current.CancellationToken));
        AssertSuccess(await store.AddCharacter(CreateCharacter("Ann", "#FF0000"), TestContext.Current.CancellationToken));

        AssertSuccess(await store.CountCharacterLines(CreateName("ann"), TestContext.Current.CancellationToken)).Should().Be(2);
        AssertSuccess(await store.DeleteCharacter(CreateName("Ann"), TestContext.Current.CancellationToken)).Should().Be(2);
        var missing = await store.DeleteCharacter(CreateName("Ann"), TestContext.Current.CancellationToken);

        AssertSuccess(await store.LoadCharacters(TestContext.Current.CancellationToken)).Should().BeEmpty();
        AssertSuccess(await store.LoadEntry(entry.Id, TestContext.Current.CancellationToken)).Should().Be(entry);
        AssertFailure(missing).Should().Be(new CharacterDoesNotExist(CreateName("Ann")));
    }

    private static CharacterName CreateName(string value) =>
        CharacterName.Create(value).Match(static name => name, static error => throw new Xunit.Sdk.XunitException(error.Message));

    private static Character CreateCharacter(string name, string hex) =>
        new(
            CreateName(name),
            NameColor.TryParse(hex).Match(static color => color, static () => throw new Xunit.Sdk.XunitException("Bad colour.")));

    private static async Task MigrateAsync(SqliteTestDatabase database)
    {
        await using var context = database.CreateContext();
        await context.Database.MigrateAsync(TestContext.Current.CancellationToken);
    }

    private static Entry CreateEntry(
        string code,
        ImmutableArray<Paragraph> paragraphs = default,
        ImmutableArray<Choice> choices = default) =>
        CreateEntry(PersistenceTestData.CreateEntryId(code), paragraphs, choices);

    private static Entry CreateEntry(
        EntryId id,
        ImmutableArray<Paragraph> paragraphs = default,
        ImmutableArray<Choice> choices = default) =>
        new(
            id,
            paragraphs.IsDefault ? [] : paragraphs,
            choices.IsDefault ? [] : choices);

    private static T AssertSuccess<T>(Result<T, EditorErrorBase> result) =>
        result.Match(
            onSuccess: static value => value,
            onFailure: error => throw new Xunit.Sdk.XunitException(
                $"Expected success but received {error.GetType().Name}."));

    private static EditorErrorBase AssertFailure<T>(Result<T, EditorErrorBase> result) =>
        result.Match(
            onSuccess: _ => throw new Xunit.Sdk.XunitException("Expected failure but received success."),
            onFailure: static error => error);

    private static EfGamebookStore CreateInterceptedStore(SqliteTestDatabase database, SaveChangesInterceptor interceptor)
    {
        var options = new DbContextOptionsBuilder<GamebookDbContext>()
            .UseSqlite(database.ConnectionString)
            .AddInterceptors(interceptor)
            .Options;
        return new EfGamebookStore(new TestDbContextFactory(options));
    }

    private sealed class AfterParagraphSaveInterceptor(Action interrupt) : SaveChangesInterceptor
    {
        public string? SavedParagraph { get; private set; }

        public string? CharacterAtBoundary { get; private set; }

        public override async ValueTask<int> SavedChangesAsync(
            SaveChangesCompletedEventData eventData,
            int result,
            CancellationToken cancellationToken = default)
        {
            var context = (GamebookDbContext)eventData.Context!;
            SavedParagraph = await context.Paragraphs.AsNoTracking().Select(paragraph => paragraph.Text).SingleAsync(cancellationToken);
            CharacterAtBoundary = await context.Characters.AsNoTracking().Select(character => character.Name).SingleAsync(cancellationToken);
            interrupt();
            return result;
        }
    }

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
