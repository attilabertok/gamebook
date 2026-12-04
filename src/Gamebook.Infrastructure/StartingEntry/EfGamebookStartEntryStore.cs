using System.Data.Common;
using Gamebook.Application.StartingEntry;
using Gamebook.Domain.Entries;
using Gamebook.Domain.Errors;
using Gamebook.Domain.Foundation;
using Gamebook.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Gamebook.Infrastructure.StartingEntry;

public sealed partial class EfGamebookStartEntryStore : IGamebookStartEntryStore
{
    private readonly EfStartEntryPersistence storage;

    public EfGamebookStartEntryStore(IDbContextFactory<GamebookDbContext> dbContextFactory, ILogger<EfGamebookStartEntryStore>? logger = null)
        : this(new EfStartEntryPersistence(dbContextFactory), logger)
    {
    }

    internal EfGamebookStartEntryStore(EfStartEntryPersistence storage, ILogger<EfGamebookStartEntryStore>? logger)
    {
        this.storage = storage;
        this.logger = logger ?? NullLogger<EfGamebookStartEntryStore>.Instance;
    }

    public Task<Result<Option<EntryId>, ReaderErrorBase>> LoadStartEntry(CancellationToken cancellationToken = default) =>
        DatabaseOperation.HandleFailure(storage.LoadStartEntry(cancellationToken), TranslateFailure);

    public Task<Result<Option<EntryId>, ReaderErrorBase>> SaveStartEntry(Option<EntryId> startEntryId, CancellationToken cancellationToken = default) =>
        DatabaseOperation.HandleFailure(storage.SaveStartEntry(startEntryId, cancellationToken), TranslateFailure, DatabaseOperation.InnerCause);

    private ReaderErrorBase TranslateFailure(DbException exception, string operation)
    {
        LogDatabaseFailure(exception, operation, DatabaseDiagnosticCode.From(exception));
        return new DatabaseFailure(exception.GetBaseException().Message);
    }
}
