using Gamebook.Application.StartingEntry;
using Gamebook.Domain.Entries;
using Gamebook.Domain.Errors;
using Gamebook.Domain.Foundation;
using Gamebook.Infrastructure.Persistence;
using Gamebook.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace Gamebook.Infrastructure.StartingEntry;

internal sealed class EfStartEntryPersistence(IDbContextFactory<GamebookDbContext> dbContextFactory) : IGamebookStartEntryStore
{
    private readonly IDbContextFactory<GamebookDbContext> dbContextFactory = dbContextFactory;

    public async Task<Result<Option<EntryId>, ReaderErrorBase>> LoadStartEntry(CancellationToken cancellationToken = default)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        var configuration = await context.GamebookConfiguration
            .AsNoTracking()
            .SingleOrDefaultAsync(entity => entity.Id == GamebookConfigurationEntity.SingletonId, cancellationToken);

        return Result<Option<EntryId>, ReaderErrorBase>.Success(MapStartEntry(configuration));
    }

    public async Task<Result<Option<EntryId>, ReaderErrorBase>> SaveStartEntry(Option<EntryId> startEntryId, CancellationToken cancellationToken = default)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        var configuration = await context.GamebookConfiguration
            .SingleOrDefaultAsync(entity => entity.Id == GamebookConfigurationEntity.SingletonId, cancellationToken);

        if (configuration is null)
        {
            if (startEntryId.Match(static _ => false, static () => true))
            {
                return Result<Option<EntryId>, ReaderErrorBase>.Success(startEntryId);
            }

            configuration = new GamebookConfigurationEntity();
            context.GamebookConfiguration.Add(configuration);
        }

        ApplyStartEntry(configuration, startEntryId);
        await context.SaveChangesAsync(cancellationToken);

        return Result<Option<EntryId>, ReaderErrorBase>.Success(startEntryId);
    }

    private static void ApplyStartEntry(GamebookConfigurationEntity configuration, Option<EntryId> startEntryId)
    {
        startEntryId.Match(
            onSome: entryId =>
            {
                configuration.StartAct = entryId.Act.Value;
                configuration.StartChapter = entryId.Chapter.Value;
                configuration.StartScene = entryId.Scene.Value;
                configuration.StartEntryCode = entryId.Code.Value;
                return 0;
            },
            onNone: () =>
            {
                configuration.StartAct = null;
                configuration.StartChapter = null;
                configuration.StartScene = null;
                configuration.StartEntryCode = null;
                return 0;
            });
    }

    private static Option<EntryId> MapStartEntry(GamebookConfigurationEntity? configuration)
    {
        if (configuration is null
            || configuration.StartAct is null
            || configuration.StartChapter is null
            || configuration.StartScene is null
            || configuration.StartEntryCode is null)
        {
            return Option<EntryId>.None();
        }

        return Option<EntryId>.Some(
            new EntryId(
                new ActId(configuration.StartAct),
                new ChapterId(configuration.StartChapter),
                new SceneId(configuration.StartScene),
                new EntryCode(configuration.StartEntryCode)));
    }
}
