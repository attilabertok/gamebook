using Gamebook.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Gamebook.Infrastructure.Tests.Component.Persistence;

internal sealed class TestDbContextFactory(DbContextOptions<GamebookDbContext> options) : IDbContextFactory<GamebookDbContext>
{
    public GamebookDbContext CreateDbContext() => new(options);

    public Task<GamebookDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(CreateDbContext());
}
