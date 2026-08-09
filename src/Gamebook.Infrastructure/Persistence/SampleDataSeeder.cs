using System.Data;
using Gamebook.Infrastructure.Persistence.Entities;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Gamebook.Infrastructure.Persistence;

public sealed class SampleDataSeeder(IDbContextFactory<GamebookDbContext> dbContextFactory)
{
    private readonly IDbContextFactory<GamebookDbContext> _dbContextFactory = dbContextFactory;

    public void Seed()
    {
        using (var readContext = _dbContextFactory.CreateDbContext())
        {
            if (ContainsEntries(readContext))
            {
                return;
            }
        }

        using var writeContext = _dbContextFactory.CreateDbContext();
        SeedCore(writeContext);
    }

    public async Task Seed(CancellationToken ct)
    {
        await using (var readContext = await _dbContextFactory.CreateDbContextAsync(ct))
        {
            if (await ContainsEntriesAsync(readContext, ct))
            {
                return;
            }
        }

        await using var writeContext = await _dbContextFactory.CreateDbContextAsync(ct);
        await SeedCoreAsync(writeContext, ct);
    }

    private static void SeedCore(GamebookDbContext context)
    {
        using var transaction = BeginImmediateSeedTransaction(context);

        if (ContainsEntries(context))
        {
            transaction.Commit();
            return;
        }

        AddSampleData(context);
        context.SaveChanges();
        transaction.Commit();
    }

    private static async Task SeedCoreAsync(GamebookDbContext context, CancellationToken ct)
    {
        await using var transaction = await BeginImmediateSeedTransactionAsync(context, ct);

        if (await ContainsEntriesAsync(context, ct))
        {
            await transaction.CommitAsync(ct);
            return;
        }

        AddSampleData(context);
        await context.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }

    private static SqliteTransaction BeginImmediateSeedTransaction(GamebookDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var connection = GetSqliteConnection(context);
        if (connection.State != ConnectionState.Open)
        {
            connection.Open();
        }

        var transaction = connection.BeginTransaction(deferred: false);
        context.Database.UseTransaction(transaction);
        return transaction;
    }

    private static async Task<SqliteTransaction> BeginImmediateSeedTransactionAsync(GamebookDbContext context, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);

        var connection = GetSqliteConnection(context);
        if (connection.State != ConnectionState.Open)
        {
            await connection.OpenAsync(ct);
        }

        var transaction = connection.BeginTransaction(deferred: false);
        context.Database.UseTransaction(transaction);
        return transaction;
    }

    private static SqliteConnection GetSqliteConnection(GamebookDbContext context) =>
        context.Database.GetDbConnection() as SqliteConnection
        ?? throw new InvalidOperationException("Sample data seeding requires a SQLite database connection.");

    private static bool ContainsEntries(GamebookDbContext context) =>
        context.Entries.AsNoTracking().Any();

    private static Task<bool> ContainsEntriesAsync(GamebookDbContext context, CancellationToken ct) =>
        context.Entries.AsNoTracking().AnyAsync(ct);

    private static void AddSampleData(GamebookDbContext context)
    {
        context.Entries.AddRange(
            CreateEntry("Act 1", "Chapter 1", "Scene 1", "1"),
            CreateEntry("Act 1", "Chapter 1", "Scene 1", "2A"),
            CreateEntry("Act 1", "Chapter 1", "Scene 1", "2B"),
            CreateEntry("Act 1", "Chapter 1", "Scene 1", "3"),
            CreateEntry("Act 1", "Chapter 1", "Scene 1", "4A"),
            CreateEntry("Act 1", "Chapter 1", "Scene 1", "4B"));

        context.Paragraphs.AddRange(
            CreateParagraph("1", 1, "You step into the observatory and brush dust from the brass console."),
            CreateParagraph("1", 2, "Two lantern-lit paths invite you deeper into the silent machine."),
            CreateParagraph("2A", 1, "A cedar door opens into a library where the air smells of rain and ink."),
            CreateParagraph("2A", 2, "Notes pinned to the shelves hint at two unfinished routes."),
            CreateParagraph("2B", 1, "The silver thread leads to a narrow bridge above a humming cavern."),
            CreateParagraph("2B", 2, "Only one stable crossing remains ahead."),
            CreateParagraph("3", 1, "You catalog the final clue and watch the mechanism settle into harmony."),
            CreateParagraph("3", 2, "For now, the observatory rests."),
            CreateParagraph("4A", 1, "You unseal a skylight and let dawn spill over the forgotten instruments."),
            CreateParagraph("4B", 1, "You reach the far balcony just as the bridge folds away behind you."));

        context.Choices.AddRange(
            CreateChoice("1", 1, "Open the cedar door", "2A"),
            CreateChoice("1", 2, "Follow the silver thread", "2B"),
            CreateChoice("2A", 1, "Inspect the catalogued clue", "3"),
            CreateChoice("2A", 2, "Climb to the skylight", "4A"),
            CreateChoice("2B", 1, "Cross the last bridge", "4B"));
    }

    private static EntryEntity CreateEntry(string act, string chapter, string scene, string code) =>
        new()
        {
            Act = act,
            Chapter = chapter,
            Scene = scene,
            Code = code
        };

    private static ParagraphEntity CreateParagraph(string code, int ordinal, string text) =>
        new()
        {
            Act = "Act 1",
            Chapter = "Chapter 1",
            Scene = "Scene 1",
            EntryCode = code,
            Ordinal = ordinal,
            Text = text
        };

    private static ChoiceEntity CreateChoice(string sourceCode, int ordinal, string text, string targetCode) =>
        new()
        {
            SourceAct = "Act 1",
            SourceChapter = "Chapter 1",
            SourceScene = "Scene 1",
            SourceEntryCode = sourceCode,
            Ordinal = ordinal,
            Text = text,
            TargetAct = "Act 1",
            TargetChapter = "Chapter 1",
            TargetScene = "Scene 1",
            TargetEntryCode = targetCode
        };
}
