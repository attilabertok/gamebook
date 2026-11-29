using System.Collections.Immutable;
using System.Data.Common;
using Gamebook.Application.Authoring;
using Gamebook.Application.Authoring.Errors;
using Gamebook.Domain;
using Gamebook.Domain.Foundation;
using Gamebook.Domain.Ids;
using Gamebook.Infrastructure.Persistence.Entities;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;

namespace Gamebook.Infrastructure.Persistence;

public sealed partial class EfGamebookStore(IDbContextFactory<GamebookDbContext> dbContextFactory, ILogger<EfGamebookStore>? logger = null) : IGamebookStore
{
    private readonly IDbContextFactory<GamebookDbContext> dbContextFactory =
        dbContextFactory ?? throw new ArgumentNullException(nameof(dbContextFactory));

    public async Task<Result<Entry, EditorError>> LoadEntry(EntryId id, CancellationToken cancellationToken = default)
    {
        try
        {
            await using var context = await dbContextFactory.CreateDbContextAsync(cancellationToken);
            var entity = await context.Entries
                .AsNoTracking()
                .Include(entry => entry.Paragraphs)
                .Include(entry => entry.SourceChoices)
                .SingleOrDefaultAsync(
                    entry => entry.Act == id.Act.Value
                        && entry.Chapter == id.Chapter.Value
                        && entry.Scene == id.Scene.Value
                        && entry.Code == id.Code.Value,
                    cancellationToken);

            return entity is null
                ? Result<Entry, EditorError>.Failure(new EntryDoesNotExist(id))
                : Result<Entry, EditorError>.Success(MapEntry(entity));
        }
        catch (DbException exception)
        {
            return DatabaseFailure<Entry>(exception);
        }
    }

    public async Task<Result<ImmutableArray<EntryId>, EditorError>> GetEntryIds(CancellationToken cancellationToken = default)
    {
        try
        {
            await using var context = await dbContextFactory.CreateDbContextAsync(cancellationToken);
            var entities = await context.Entries
                .AsNoTracking()
                .OrderBy(entry => entry.Act)
                .ThenBy(entry => entry.Chapter)
                .ThenBy(entry => entry.Scene)
                .ThenBy(entry => entry.Code)
                .Select(entry => new
                {
                    entry.Act,
                    entry.Chapter,
                    entry.Scene,
                    entry.Code,
                })
                .ToListAsync(cancellationToken);

            return Result<ImmutableArray<EntryId>, EditorError>.Success(
            [
                .. entities
                    .Select(entity => CreateEntryId(entity.Act, entity.Chapter, entity.Scene, entity.Code))
            ]);
        }
        catch (DbException exception)
        {
            return DatabaseFailure<ImmutableArray<EntryId>>(exception);
        }
    }

    public async Task<Result<Unit, EditorError>> CreateEntryIfAbsent(Entry entry, CancellationToken cancellationToken = default)
    {
        try
        {
            await using var context = await dbContextFactory.CreateDbContextAsync(cancellationToken);
            await using var transaction = await BeginImmediateTransactionAsync(context, cancellationToken);

            var alreadyExists = await context.Entries
                .AsNoTracking()
                .AnyAsync(
                    entity => entity.Act == entry.Id.Act.Value
                        && entity.Chapter == entry.Id.Chapter.Value
                        && entity.Scene == entry.Id.Scene.Value
                        && entity.Code == entry.Id.Code.Value,
                    cancellationToken);
            if (alreadyExists)
            {
                return Result<Unit, EditorError>.Failure(new EntryAlreadyExists(entry.Id));
            }

            var missingTarget = await FindMissingTargetAsync(context, entry, cancellationToken);
            if (missingTarget is { } target)
            {
                return Result<Unit, EditorError>.Failure(new EntryDoesNotExist(target));
            }

            context.Entries.Add(MapEntryEntity(entry));
            context.Paragraphs.AddRange(MapParagraphEntities(entry));
            context.Choices.AddRange(MapChoiceEntities(entry));
            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return Result<Unit, EditorError>.Success(Unit.Value);
        }
        catch (DbUpdateException exception)
            when (TryGetDbException(exception) is SqliteException sqliteException
                && IsUniqueConstraintViolation(sqliteException))
        {
            return Result<Unit, EditorError>.Failure(new EntryAlreadyExists(entry.Id));
        }
        catch (DbUpdateException exception) when (TryGetDbException(exception) is { } dbException)
        {
            return DatabaseFailure<Unit>(dbException);
        }
        catch (DbException exception)
        {
            return DatabaseFailure<Unit>(exception);
        }
    }

    public async Task<Result<Unit, EditorError>> SaveEntry(Entry entry, CancellationToken cancellationToken = default)
    {
        try
        {
            await using var context = await dbContextFactory.CreateDbContextAsync(cancellationToken);
            await using var transaction = await BeginImmediateTransactionAsync(context, cancellationToken);

            var missingTarget = await FindMissingTargetAsync(context, entry, cancellationToken);
            if (missingTarget is { } target)
            {
                return Result<Unit, EditorError>.Failure(new EntryDoesNotExist(target));
            }

            var existingEntry = await context.Entries
                .SingleOrDefaultAsync(
                    entity => entity.Act == entry.Id.Act.Value
                        && entity.Chapter == entry.Id.Chapter.Value
                        && entity.Scene == entry.Id.Scene.Value
                        && entity.Code == entry.Id.Code.Value,
                    cancellationToken);

            if (existingEntry is null)
            {
                context.Entries.Add(MapEntryEntity(entry));
            }

            await ReplaceChildrenAsync(context, entry, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return Result<Unit, EditorError>.Success(Unit.Value);
        }
        catch (DbUpdateException exception) when (TryGetDbException(exception) is { } dbException)
        {
            return DatabaseFailure<Unit>(dbException);
        }
        catch (DbException exception)
        {
            return DatabaseFailure<Unit>(exception);
        }
    }

    public async Task<Result<Unit, EditorError>> DeleteEntry(EntryId id, CancellationToken cancellationToken = default)
    {
        try
        {
            await using var context = await dbContextFactory.CreateDbContextAsync(cancellationToken);
            await using var transaction = await BeginImmediateTransactionAsync(context, cancellationToken);

            var entry = await context.Entries
                .SingleOrDefaultAsync(
                    entity => entity.Act == id.Act.Value
                        && entity.Chapter == id.Chapter.Value
                        && entity.Scene == id.Scene.Value
                        && entity.Code == id.Code.Value,
                    cancellationToken);
            if (entry is null)
            {
                return Result<Unit, EditorError>.Failure(new EntryDoesNotExist(id));
            }

            var inboundReferences = await context.Choices
                .AsNoTracking()
                .Where(choice => choice.TargetAct == id.Act.Value
                    && choice.TargetChapter == id.Chapter.Value
                    && choice.TargetScene == id.Scene.Value
                    && choice.TargetEntryCode == id.Code.Value)
                .OrderBy(choice => choice.SourceAct)
                .ThenBy(choice => choice.SourceChapter)
                .ThenBy(choice => choice.SourceScene)
                .ThenBy(choice => choice.SourceEntryCode)
                .ThenBy(choice => choice.Ordinal)
                .Select(choice => new
                {
                    choice.SourceAct,
                    choice.SourceChapter,
                    choice.SourceScene,
                    choice.SourceEntryCode,
                    choice.Text,
                })
                .ToListAsync(cancellationToken);
            var isConfiguredStart = await context.GamebookConfiguration
                .AsNoTracking()
                .AnyAsync(
                    configuration => configuration.Id == GamebookConfigurationEntity.SingletonId
                        && configuration.StartAct == id.Act.Value
                        && configuration.StartChapter == id.Chapter.Value
                        && configuration.StartScene == id.Scene.Value
                        && configuration.StartEntryCode == id.Code.Value,
                    cancellationToken);

            if (inboundReferences.Count > 0)
            {
                return Result<Unit, EditorError>.Failure(
                    new EntryHasInboundReferences(
                        id,
                        [
                            .. inboundReferences
                                .Select(reference => new EntryReference(
                                    CreateEntryId(
                                        reference.SourceAct,
                                        reference.SourceChapter,
                                        reference.SourceScene,
                                        reference.SourceEntryCode),
                                    reference.Text))
                        ]));
            }

            if (isConfiguredStart)
            {
                return Result<Unit, EditorError>.Failure(new EntryIsConfiguredStart(id));
            }

            context.Entries.Remove(entry);
            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return Result<Unit, EditorError>.Success(Unit.Value);
        }
        catch (DbUpdateException exception) when (TryGetDbException(exception) is { } dbException)
        {
            return DatabaseFailure<Unit>(dbException);
        }
        catch (DbException exception)
        {
            return DatabaseFailure<Unit>(exception);
        }
    }

    public async Task<Result<ImmutableArray<Entry>, EditorError>> LoadEntries(CancellationToken cancellationToken = default)
    {
        try
        {
            await using var context = await dbContextFactory.CreateDbContextAsync(cancellationToken);
            var entities = await context.Entries
                .AsNoTracking()
                .Include(entry => entry.Paragraphs)
                .Include(entry => entry.SourceChoices)
                .OrderBy(entry => entry.Act)
                .ThenBy(entry => entry.Chapter)
                .ThenBy(entry => entry.Scene)
                .ThenBy(entry => entry.Code)
                .ToListAsync(cancellationToken);

            return Result<ImmutableArray<Entry>, EditorError>.Success(
                [.. entities.Select(MapEntry)]);
        }
        catch (DbException exception)
        {
            return DatabaseFailure<ImmutableArray<Entry>>(exception);
        }
    }

    public async Task<Result<ImmutableArray<Character>, EditorError>> LoadCharacters(CancellationToken cancellationToken = default)
    {
        try
        {
            await using var context = await dbContextFactory.CreateDbContextAsync(cancellationToken);
            var entities = await context.Characters
                .AsNoTracking()
                .OrderBy(character => character.Name)
                .ToListAsync(cancellationToken);

            return Result<ImmutableArray<Character>, EditorError>.Success(
                [.. entities.SelectMany(MapCharacter)]);
        }
        catch (DbException exception)
        {
            return DatabaseFailure<ImmutableArray<Character>>(exception);
        }
    }

    public async Task<Result<Unit, EditorError>> AddCharacter(Character character, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(character);

        try
        {
            await using var context = await dbContextFactory.CreateDbContextAsync(cancellationToken);
            await using var transaction = await BeginImmediateTransactionAsync(context, cancellationToken);

            if (await CharacterExistsAsync(context, character.Name, cancellationToken))
            {
                return Result<Unit, EditorError>.Failure(new CharacterAlreadyExists(character.Name));
            }

            context.Characters.Add(new CharacterEntity
            {
                Name = character.Name.Value,
                NameColor = character.Color.Hex,
            });
            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return Result<Unit, EditorError>.Success(Unit.Value);
        }
        catch (DbUpdateException exception)
            when (TryGetDbException(exception) is SqliteException sqliteException
                && IsUniqueConstraintViolation(sqliteException))
        {
            return Result<Unit, EditorError>.Failure(new CharacterAlreadyExists(character.Name));
        }
        catch (DbUpdateException exception) when (TryGetDbException(exception) is { } dbException)
        {
            return DatabaseFailure<Unit>(dbException);
        }
        catch (DbException exception)
        {
            return DatabaseFailure<Unit>(exception);
        }
    }

    public async Task<Result<Unit, EditorError>> SetCharacterColor(
        CharacterName name,
        NameColor color,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(name);

        try
        {
            await using var context = await dbContextFactory.CreateDbContextAsync(cancellationToken);
            var updated = await context.Characters
                .Where(character => character.Name == name.Value)
                .ExecuteUpdateAsync(setters => setters.SetProperty(character => character.NameColor, color.Hex), cancellationToken);

            return updated == 0
                ? Result<Unit, EditorError>.Failure(new CharacterDoesNotExist(name))
                : Result<Unit, EditorError>.Success(Unit.Value);
        }
        catch (DbException exception)
        {
            return DatabaseFailure<Unit>(exception);
        }
    }

    public async Task<Result<int, EditorError>> RenameCharacter(
        CharacterName from,
        CharacterName to,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(from);
        ArgumentNullException.ThrowIfNull(to);

        try
        {
            await using var context = await dbContextFactory.CreateDbContextAsync(cancellationToken);
            await using var transaction = await BeginImmediateTransactionAsync(context, cancellationToken);

            if (!await CharacterExistsAsync(context, from, cancellationToken))
            {
                return Result<int, EditorError>.Failure(new CharacterDoesNotExist(from));
            }

            if (!from.Equals(to) && await CharacterExistsAsync(context, to, cancellationToken))
            {
                return Result<int, EditorError>.Failure(new CharacterAlreadyExists(to));
            }

            var rewrittenLines = 0;
            var paragraphs = await context.Paragraphs
                .Where(paragraph => paragraph.Text.Contains('['))
                .ToListAsync(cancellationToken);
            foreach (var paragraph in paragraphs)
            {
                var (text, referenceCount) = new CharacterReferenceRename(from, to).Apply(paragraph.Text);
                if (referenceCount > 0)
                {
                    if (text.Length > ParagraphEntity.TextMaxLength)
                    {
                        return Result<int, EditorError>.Failure(new InvalidCharacter(
                            $"Renaming would make a paragraph in entry {paragraph.Act}/{paragraph.Chapter}/{paragraph.Scene}/{paragraph.EntryCode} longer than {ParagraphEntity.TextMaxLength} characters."));
                    }

                    paragraph.Text = text;
                    rewrittenLines += referenceCount;
                }
            }

            await context.SaveChangesAsync(cancellationToken);
            await context.Characters
                .Where(character => character.Name == from.Value)
                .ExecuteUpdateAsync(setters => setters.SetProperty(character => character.Name, to.Value), cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return Result<int, EditorError>.Success(rewrittenLines);
        }
        catch (SqliteException exception) when (IsUniqueConstraintViolation(exception))
        {
            // ExecuteUpdateAsync surfaces the raw SqliteException rather than a DbUpdateException.
            return Result<int, EditorError>.Failure(new CharacterAlreadyExists(to));
        }
        catch (DbUpdateException exception)
            when (TryGetDbException(exception) is SqliteException sqliteException
                && IsUniqueConstraintViolation(sqliteException))
        {
            return Result<int, EditorError>.Failure(new CharacterAlreadyExists(to));
        }
        catch (DbUpdateException exception) when (TryGetDbException(exception) is { } dbException)
        {
            return DatabaseFailure<int>(dbException);
        }
        catch (DbException exception)
        {
            return DatabaseFailure<int>(exception);
        }
    }

    public async Task<Result<int, EditorError>> DeleteCharacter(CharacterName name, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(name);

        try
        {
            await using var context = await dbContextFactory.CreateDbContextAsync(cancellationToken);
            await using var transaction = await BeginImmediateTransactionAsync(context, cancellationToken);

            var deleted = await context.Characters
                .Where(character => character.Name == name.Value)
                .ExecuteDeleteAsync(cancellationToken);
            if (deleted == 0)
            {
                return Result<int, EditorError>.Failure(new CharacterDoesNotExist(name));
            }

            var lines = await CountLinesAsync(context, name, cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return Result<int, EditorError>.Success(lines);
        }
        catch (DbException exception)
        {
            return DatabaseFailure<int>(exception);
        }
    }

    public async Task<Result<int, EditorError>> CountCharacterLines(CharacterName name, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(name);

        try
        {
            await using var context = await dbContextFactory.CreateDbContextAsync(cancellationToken);
            return Result<int, EditorError>.Success(await CountLinesAsync(context, name, cancellationToken));
        }
        catch (DbException exception)
        {
            return DatabaseFailure<int>(exception);
        }
    }

    // SQLite NOCASE folds ASCII only, while CharacterName uses OrdinalIgnoreCase (full Unicode),
    // so names differing only by non-ASCII case are distinct keys in the database.
    private static Task<bool> CharacterExistsAsync(
        GamebookDbContext context,
        CharacterName name,
        CancellationToken cancellationToken = default) =>
        context.Characters
            .AsNoTracking()
            .AnyAsync(character => character.Name == name.Value, cancellationToken);

    private static async Task<int> CountLinesAsync(
        GamebookDbContext context,
        CharacterName name,
        CancellationToken cancellationToken = default)
    {
        var texts = await context.Paragraphs
            .AsNoTracking()
            .Where(paragraph => paragraph.Text.Contains('['))
            .Select(paragraph => paragraph.Text)
            .ToListAsync(cancellationToken);

        return texts.Sum(text => SpeakerTagParser.CountLines(text, name.Value));
    }

    private static IEnumerable<Character> MapCharacter(CharacterEntity entity) =>
        CharacterName.Create(entity.Name).Match(
            onSuccess: name =>
            [
                new Character(name, NameColor.TryParse(entity.NameColor).Match(color => color, () => NameColor.Default)),
            ],
            onFailure: static _ => Enumerable.Empty<Character>());

    private static async Task<EntryId?> FindMissingTargetAsync(
        GamebookDbContext context,
        Entry entry,
        CancellationToken cancellationToken = default)
    {
        foreach (var target in entry.Choices
                     .Select(choice => choice.Target)
                     .Distinct()
                     .Where(target => target != entry.Id))
        {
            var exists = await context.Entries
                .AsNoTracking()
                .AnyAsync(
                    entity => entity.Act == target.Act.Value
                        && entity.Chapter == target.Chapter.Value
                        && entity.Scene == target.Scene.Value
                        && entity.Code == target.Code.Value,
                    cancellationToken);

            if (!exists)
            {
                return target;
            }
        }

        return null;
    }

    private static async Task<IDbContextTransaction> BeginImmediateTransactionAsync(
        GamebookDbContext context,
        CancellationToken cancellationToken = default)
    {
        await context.Database.OpenConnectionAsync(cancellationToken);

        var connection = (SqliteConnection)context.Database.GetDbConnection();
        var transaction = connection.BeginTransaction(deferred: false);
        return context.Database.UseTransaction(transaction)
            ?? throw new InvalidOperationException("Could not enlist the SQLite transaction.");
    }

    private static async Task ReplaceChildrenAsync(
        GamebookDbContext context,
        Entry entry,
        CancellationToken cancellationToken = default)
    {
        await context.Paragraphs
            .Where(
                paragraph => paragraph.Act == entry.Id.Act.Value
                    && paragraph.Chapter == entry.Id.Chapter.Value
                    && paragraph.Scene == entry.Id.Scene.Value
                    && paragraph.EntryCode == entry.Id.Code.Value)
            .ExecuteDeleteAsync(cancellationToken);
        await context.Choices
            .Where(
                choice => choice.SourceAct == entry.Id.Act.Value
                    && choice.SourceChapter == entry.Id.Chapter.Value
                    && choice.SourceScene == entry.Id.Scene.Value
                    && choice.SourceEntryCode == entry.Id.Code.Value)
            .ExecuteDeleteAsync(cancellationToken);

        context.Paragraphs.AddRange(MapParagraphEntities(entry));
        context.Choices.AddRange(MapChoiceEntities(entry));
    }

    private static EntryEntity MapEntryEntity(Entry entry) =>
        new()
        {
            Act = entry.Id.Act.Value,
            Chapter = entry.Id.Chapter.Value,
            Scene = entry.Id.Scene.Value,
            Code = entry.Id.Code.Value,
        };

    private static IEnumerable<ParagraphEntity> MapParagraphEntities(Entry entry) =>
        entry.Paragraphs.Select(
            (paragraph, index) => new ParagraphEntity
            {
                Act = entry.Id.Act.Value,
                Chapter = entry.Id.Chapter.Value,
                Scene = entry.Id.Scene.Value,
                EntryCode = entry.Id.Code.Value,
                Ordinal = index + 1,
                Text = paragraph.Text,
            });

    private static IEnumerable<ChoiceEntity> MapChoiceEntities(Entry entry) =>
        entry.Choices.Select(
            (choice, index) => new ChoiceEntity
            {
                SourceAct = entry.Id.Act.Value,
                SourceChapter = entry.Id.Chapter.Value,
                SourceScene = entry.Id.Scene.Value,
                SourceEntryCode = entry.Id.Code.Value,
                Ordinal = index + 1,
                Text = choice.Text,
                TargetAct = choice.Target.Act.Value,
                TargetChapter = choice.Target.Chapter.Value,
                TargetScene = choice.Target.Scene.Value,
                TargetEntryCode = choice.Target.Code.Value,
            });

    private static Entry MapEntry(EntryEntity entity) =>
        new(
            CreateEntryId(entity.Act, entity.Chapter, entity.Scene, entity.Code),
            [
                .. entity.Paragraphs
                    .OrderBy(paragraph => paragraph.Ordinal)
                    .Select(paragraph => new Paragraph(paragraph.Text))
            ],
            [
                .. entity.SourceChoices
                    .OrderBy(choice => choice.Ordinal)
                    .Select(choice => new Choice(
                        choice.Text,
                        CreateEntryId(
                            choice.TargetAct,
                            choice.TargetChapter,
                            choice.TargetScene,
                            choice.TargetEntryCode)))
            ]);

    private static EntryId CreateEntryId(string act, string chapter, string scene, string code) =>
        new(new ActId(act), new ChapterId(chapter), new SceneId(scene), new EntryCode(code));

    private static DbException? TryGetDbException(DbUpdateException exception) =>
        exception.GetBaseException() as DbException;

    private static bool IsUniqueConstraintViolation(SqliteException exception) =>
        exception.SqliteErrorCode == 19
        && exception.SqliteExtendedErrorCode is 1555 or 2067;

    private static Result<T, EditorError> CreateDatabaseFailure<T>(DbException exception) =>
        Result<T, EditorError>.Failure(new EditorDatabaseFailure(exception.GetBaseException().Message));
}
