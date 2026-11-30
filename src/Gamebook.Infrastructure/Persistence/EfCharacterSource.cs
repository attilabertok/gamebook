using System.Collections.Immutable;
using Gamebook.Application;
using Gamebook.Domain;
using Gamebook.Domain.Errors;
using Gamebook.Domain.Foundation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Gamebook.Infrastructure.Persistence;

public sealed partial class EfCharacterSource : ICharacterSource
{
    private readonly EfCharacterQueries storage;

    public EfCharacterSource(IDbContextFactory<GamebookDbContext> dbContextFactory, ILogger<EfCharacterSource>? logger = null)
        : this(new EfCharacterQueries(dbContextFactory), logger)
    {
    }

    public Task<Result<ImmutableArray<Character>, ReaderError>> LoadCharacters(CancellationToken cancellationToken = default) =>
        DatabaseOperation.HandleFailure(storage.LoadCharacters(cancellationToken), TranslateFailure);
}
