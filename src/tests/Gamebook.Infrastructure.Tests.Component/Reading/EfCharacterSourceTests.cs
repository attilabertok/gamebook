using FluentAssertions;
using Gamebook.Domain.Errors;
using Gamebook.Infrastructure.Persistence;
using Gamebook.Infrastructure.Persistence.Entities;
using Gamebook.Infrastructure.Reading;
using Gamebook.Infrastructure.Tests.Component.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Gamebook.Infrastructure.Tests.Component.Reading;

public sealed class EfCharacterSourceTests
{
    [Fact]
    public async Task Should_ReturnCharactersInNameOrderWithTheirStoredColours()
    {
        using var database = new SqliteTestDatabase(nameof(Should_ReturnCharactersInNameOrderWithTheirStoredColours));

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
    public async Task Should_ReturnDatabaseFailure_When_TheBookDirectoryIsMissing()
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
