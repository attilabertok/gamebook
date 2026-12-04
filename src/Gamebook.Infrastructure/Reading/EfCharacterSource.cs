using System.Collections.Immutable;
using System.Data.Common;
using Gamebook.Application.Reading;
using Gamebook.Domain.Characters;
using Gamebook.Domain.Errors;
using Gamebook.Domain.Foundation;
using Gamebook.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Gamebook.Infrastructure.Reading;

public sealed partial class EfCharacterSource : ICharacterSource
{
    private readonly EfCharacterQueries storage;

    public EfCharacterSource(IDbContextFactory<GamebookDbContext> dbContextFactory, ILogger<EfCharacterSource>? logger = null)
        : this(new EfCharacterQueries(dbContextFactory), logger)
    {
    }

    internal EfCharacterSource(EfCharacterQueries storage, ILogger<EfCharacterSource>? logger)
    {
        this.storage = storage;
        this.logger = logger ?? NullLogger<EfCharacterSource>.Instance;
    }

    public Task<Result<ImmutableArray<Character>, ReaderErrorBase>> LoadCharacters(CancellationToken cancellationToken = default) =>
        DatabaseOperation.HandleFailure(storage.LoadCharacters(cancellationToken), TranslateFailure);

    private ReaderErrorBase TranslateFailure(DbException exception, string operation)
    {
        CharacterLoadFailed(exception, DatabaseDiagnosticCode.From(exception));
        return new DatabaseFailure(exception.GetBaseException().Message);
    }
}
