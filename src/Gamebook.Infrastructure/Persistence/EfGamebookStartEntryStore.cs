using Gamebook.Application;
using Gamebook.Domain.Errors;
using Gamebook.Domain.Foundation;
using Gamebook.Domain.Ids;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Gamebook.Infrastructure.Persistence;

public sealed partial class EfGamebookStartEntryStore : IGamebookStartEntryStore
{
    private readonly EfStartEntryPersistence storage;

    public EfGamebookStartEntryStore(IDbContextFactory<GamebookDbContext> dbContextFactory, ILogger<EfGamebookStartEntryStore>? logger = null)
        : this(new EfStartEntryPersistence(dbContextFactory), logger)
    {
    }

    public Task<Result<Option<EntryId>, ReaderError>> LoadStartEntry(CancellationToken cancellationToken = default) =>
        DatabaseOperation.HandleFailure(storage.LoadStartEntry(cancellationToken), TranslateFailure);

    public Task<Result<Option<EntryId>, ReaderError>> SaveStartEntry(Option<EntryId> startEntryId, CancellationToken cancellationToken = default) =>
        DatabaseOperation.HandleFailure(storage.SaveStartEntry(startEntryId, cancellationToken), TranslateFailure, DatabaseOperation.InnerCause);
}
