using System.Data.Common;
using Gamebook.Application;
using Gamebook.Domain;
using Gamebook.Domain.Errors;
using Gamebook.Domain.Foundation;
using Gamebook.Domain.Ids;
using Gamebook.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Gamebook.Infrastructure.Persistence;

public sealed partial class EfGamebookStartEntryStore(IDbContextFactory<GamebookDbContext> dbContextFactory, ILogger<EfGamebookStartEntryStore>? logger = null) : IGamebookStartEntryStore
{
    private readonly IDbContextFactory<GamebookDbContext> dbContextFactory = dbContextFactory;

    public async Task<Result<Option<EntryId>, ReaderError>> LoadStartEntry(CancellationToken cancellationToken = default)
    {
        try
        {
            await using var context = await dbContextFactory.CreateDbContextAsync(cancellationToken);

            var configuration = await context.GamebookConfiguration
                .AsNoTracking()
                .SingleOrDefaultAsync(entity => entity.Id == GamebookConfigurationEntity.SingletonId, cancellationToken);

            return Result<Option<EntryId>, ReaderError>.Success(MapStartEntry(configuration));
        }
        catch (DbException exception)
        {
            return DatabaseFailure<Option<EntryId>>(exception);
        }
    }

    public async Task<Result<Option<EntryId>, ReaderError>> SaveStartEntry(Option<EntryId> startEntryId, CancellationToken cancellationToken = default)
    {
        try
        {
            await using var context = await dbContextFactory.CreateDbContextAsync(cancellationToken);

            var configuration = await context.GamebookConfiguration
                .SingleOrDefaultAsync(entity => entity.Id == GamebookConfigurationEntity.SingletonId, cancellationToken);

            if (configuration is null)
            {
                if (startEntryId.Match(static _ => false, static () => true))
                {
                    return Result<Option<EntryId>, ReaderError>.Success(startEntryId);
                }

                configuration = new GamebookConfigurationEntity();
                context.GamebookConfiguration.Add(configuration);
            }

            ApplyStartEntry(configuration, startEntryId);
            await context.SaveChangesAsync(cancellationToken);

            return Result<Option<EntryId>, ReaderError>.Success(startEntryId);
        }
        catch (DbUpdateException exception) when (exception.InnerException is DbException dbException)
        {
            return DatabaseFailure<Option<EntryId>>(dbException);
        }
        catch (DbException exception)
        {
            return DatabaseFailure<Option<EntryId>>(exception);
        }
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

    private static Result<T, ReaderError> CreateDatabaseFailure<T>(DbException exception) =>
        Result<T, ReaderError>.Failure(new DatabaseFailure(exception.GetBaseException().Message));
}
