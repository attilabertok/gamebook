using System.Collections.Immutable;
using Gamebook.Application;
using Gamebook.Domain;
using Gamebook.Domain.Errors;
using Gamebook.Domain.Foundation;
using Gamebook.Domain.Ids;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Gamebook.Infrastructure.Persistence;

public sealed partial class EfEntrySource : IEntrySource
{
    private readonly EfEntryQueries storage;

    public EfEntrySource(IDbContextFactory<GamebookDbContext> dbContextFactory, ILogger<EfEntrySource>? logger = null)
        : this(new EfEntryQueries(dbContextFactory), logger)
    {
    }

    public Task<Result<Entry, ReaderError>> LoadEntry(EntryId id, CancellationToken cancellationToken = default) =>
        DatabaseOperation.HandleFailure(storage.LoadEntry(id, cancellationToken), TranslateFailure);

    public Task<Result<ImmutableArray<EntryId>, ReaderError>> GetEntryIds(CancellationToken cancellationToken = default) =>
        DatabaseOperation.HandleFailure(storage.GetEntryIds(cancellationToken), TranslateFailure);
}
