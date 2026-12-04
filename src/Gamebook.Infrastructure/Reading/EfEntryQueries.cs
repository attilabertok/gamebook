using System.Collections.Immutable;
using Gamebook.Application.Reading;
using Gamebook.Domain.Entries;
using Gamebook.Domain.Errors;
using Gamebook.Domain.Foundation;
using Gamebook.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Gamebook.Infrastructure.Reading;

internal sealed class EfEntryQueries(IDbContextFactory<GamebookDbContext> dbContextFactory) : IEntrySource
{
    private readonly IDbContextFactory<GamebookDbContext> dbContextFactory = dbContextFactory;

    public async Task<Result<Entry, ReaderErrorBase>> LoadEntry(EntryId id, CancellationToken cancellationToken = default)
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
            ? Result<Entry, ReaderErrorBase>.Failure(new EntryNotFound(id))
            : Result<Entry, ReaderErrorBase>.Success(EntryMapping.ToEntry(entity));
    }

    public async Task<Result<ImmutableArray<EntryId>, ReaderErrorBase>> GetEntryIds(CancellationToken cancellationToken = default)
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

        return Result<ImmutableArray<EntryId>, ReaderErrorBase>.Success(
            [.. ids.Select(entry => EntryMapping.CreateEntryId(entry.Act, entry.Chapter, entry.Scene, entry.Code))]);
    }
}
