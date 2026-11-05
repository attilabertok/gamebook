using FluentAssertions;
using Gamebook.Domain.Errors;
using Gamebook.Infrastructure.Persistence;
using Gamebook.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace Gamebook.Infrastructure.Tests;

public sealed class EfCharacterSourceTests
{
    [Fact]
    public async Task LoadCharacters_returns_seeded_characters_ordered_by_name()
    {
        using var database = new SqliteTestDatabase(nameof(LoadCharacters_returns_seeded_characters_ordered_by_name));

        await using (var context = database.CreateContext())
        {
            await context.Database.MigrateAsync(TestContext.Current.CancellationToken);
            context.Characters.AddRange(
                new CharacterEntity { Name = "bob", NameColor = "#00FF00" },
                new CharacterEntity { Name = "Ann", NameColor = "#FF0000" });
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        var source = new EfCharacterSource(database.CreateFactory());

        var characters = PersistenceTestData.UnwrapSuccess(
            await source.LoadCharacters(TestContext.Current.CancellationToken));

        characters.Select(character => (character.Name.Value, character.Color.Hex))
            .Should().Equal(("Ann", "#FF0000"), ("bob", "#00FF00"));
    }

    [Fact]
    public async Task LoadCharacters_maps_database_failure()
    {
        var missingDirectory = Path.Combine(
            AppContext.BaseDirectory,
            "missing",
            Guid.NewGuid().ToString("N"),
            "gamebook.db");
        var options = new DbContextOptionsBuilder<GamebookDbContext>()
            .UseSqlite($"Data Source={missingDirectory};Pooling=False")
            .Options;
        var source = new EfCharacterSource(new TestDbContextFactory(options));

        var result = await source.LoadCharacters(TestContext.Current.CancellationToken);

        PersistenceTestData.UnwrapFailure(result).Should().BeOfType<DatabaseFailure>();
    }
}
