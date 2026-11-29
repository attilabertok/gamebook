using System.Collections.Immutable;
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

public sealed partial class EfEntrySource(IDbContextFactory<GamebookDbContext> dbContextFactory, ILogger<EfEntrySource>? logger = null) : IEntrySource
{
    private readonly IDbContextFactory<GamebookDbContext> dbContextFactory = dbContextFactory;

    public async Task<Result<Entry, ReaderError>> LoadEntry(EntryId id, CancellationToken cancellationToken = default)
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
                ? Result<Entry, ReaderError>.Failure(new EntryNotFound(id))
                : Result<Entry, ReaderError>.Success(EntryMapping.ToEntry(entity));
        }
        catch (DbException exception)
        {
            return DatabaseFailure<Entry>(exception);
        }
    }

    public async Task<Result<ImmutableArray<EntryId>, ReaderError>> GetEntryIds(CancellationToken cancellationToken = default)
    {
        try
        {
            await using var context = await dbContextFactory.CreateDbContextAsync(cancellationToken);

            var ids = await context.Entries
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

            return Result<ImmutableArray<EntryId>, ReaderError>.Success(
                [.. ids.Select(entry => EntryMapping.CreateEntryId(entry.Act, entry.Chapter, entry.Scene, entry.Code))]);
        }
        catch (DbException exception)
        {
            return DatabaseFailure<ImmutableArray<EntryId>>(exception);
        }
    }

    private static Result<T, ReaderError> CreateDatabaseFailure<T>(DbException exception) =>
        Result<T, ReaderError>.Failure(new DatabaseFailure(exception.GetBaseException().Message));
}
