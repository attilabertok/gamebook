using System.Collections.Immutable;
using Gamebook.Application.Reading;
using Gamebook.Domain.Characters;
using Gamebook.Domain.Errors;
using Gamebook.Domain.Foundation;
using Gamebook.Infrastructure.Persistence;
using Gamebook.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace Gamebook.Infrastructure.Reading;

internal sealed class EfCharacterQueries(IDbContextFactory<GamebookDbContext> dbContextFactory) : ICharacterSource
{
    private readonly IDbContextFactory<GamebookDbContext> dbContextFactory = dbContextFactory;

    public async Task<Result<ImmutableArray<Character>, ReaderErrorBase>> LoadCharacters(CancellationToken cancellationToken = default)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        var entities = await context.Characters
            .AsNoTracking()
            .OrderBy(character => character.Name)
            .ToListAsync(cancellationToken);

        return Result<ImmutableArray<Character>, ReaderErrorBase>.Success(
            [.. entities.SelectMany(MapCharacter)]);
    }

    private static IEnumerable<Character> MapCharacter(CharacterEntity entity) =>
        CharacterName.Create(entity.Name).Match(
            onSuccess: name =>
            [
                new Character(name, NameColor.TryParse(entity.NameColor).Match(color => color, () => NameColor.Default)),
            ],
            onFailure: static _ => Enumerable.Empty<Character>());
}
