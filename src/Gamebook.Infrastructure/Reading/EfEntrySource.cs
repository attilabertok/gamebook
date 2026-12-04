using System.Collections.Immutable;
using System.Data.Common;
using Gamebook.Application.Reading;
using Gamebook.Domain.Entries;
using Gamebook.Domain.Errors;
using Gamebook.Domain.Foundation;
using Gamebook.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Gamebook.Infrastructure.Reading;

public sealed partial class EfEntrySource : IEntrySource
{
    private readonly EfEntryQueries storage;

    public EfEntrySource(IDbContextFactory<GamebookDbContext> dbContextFactory, ILogger<EfEntrySource>? logger = null)
        : this(new EfEntryQueries(dbContextFactory), logger)
    {
    }

    internal EfEntrySource(EfEntryQueries storage, ILogger<EfEntrySource>? logger)
    {
        this.storage = storage;
        this.logger = logger ?? NullLogger<EfEntrySource>.Instance;
    }

    public Task<Result<Entry, ReaderErrorBase>> LoadEntry(EntryId id, CancellationToken cancellationToken = default) =>
        DatabaseOperation.HandleFailure(storage.LoadEntry(id, cancellationToken), TranslateFailure);

    public Task<Result<ImmutableArray<EntryId>, ReaderErrorBase>> GetEntryIds(CancellationToken cancellationToken = default) =>
        DatabaseOperation.HandleFailure(storage.GetEntryIds(cancellationToken), TranslateFailure);

    private ReaderErrorBase TranslateFailure(DbException exception, string operation)
    {
        LogDatabaseFailure(exception, operation, DatabaseDiagnosticCode.From(exception));
        return new DatabaseFailure(exception.GetBaseException().Message);
    }
}
