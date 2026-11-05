using Gamebook.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace Gamebook.Infrastructure.Persistence;

public sealed class GamebookDbContext(DbContextOptions<GamebookDbContext> options) : DbContext(options)
{
    internal DbSet<EntryEntity> Entries => Set<EntryEntity>();

    internal DbSet<ParagraphEntity> Paragraphs => Set<ParagraphEntity>();

    internal DbSet<ChoiceEntity> Choices => Set<ChoiceEntity>();

    internal DbSet<GamebookConfigurationEntity> GamebookConfiguration => Set<GamebookConfigurationEntity>();

    internal DbSet<CharacterEntity> Characters => Set<CharacterEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(GamebookDbContext).Assembly);
    }
}
