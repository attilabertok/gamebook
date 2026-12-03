using System.Collections.Immutable;
using Gamebook.Application.Reading;
using Gamebook.Domain.Characters;
using Gamebook.Domain.Errors;
using Gamebook.Domain.Foundation;
using Microsoft.EntityFrameworkCore;

namespace Gamebook.Infrastructure.Persistence;

internal sealed class EfCharacterQueries(IDbContextFactory<GamebookDbContext> dbContextFactory) : ICharacterSource
{
    private readonly IDbContextFactory<GamebookDbContext> dbContextFactory = dbContextFactory;

    public async Task<Result<ImmutableArray<Character>, ReaderError>> LoadCharacters(CancellationToken cancellationToken = default)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        var entities = await context.Characters
            .AsNoTracking()
            .OrderBy(character => character.Name)
            .ToListAsync(cancellationToken);

        return Result<ImmutableArray<Character>, ReaderError>.Success(
            [.. entities.SelectMany(MapCharacter)]);
    }

    private static IEnumerable<Character> MapCharacter(Entities.CharacterEntity entity) =>
        CharacterName.Create(entity.Name).Match(
            onSuccess: name =>
            [
                new Character(name, NameColor.TryParse(entity.NameColor).Match(color => color, () => NameColor.Default)),
            ],
            onFailure: static _ => Enumerable.Empty<Character>());
}
