using System.Collections.Immutable;
using System.Data.Common;
using Gamebook.Application;
using Gamebook.Domain;
using Gamebook.Domain.Errors;
using Gamebook.Domain.Foundation;
using Microsoft.EntityFrameworkCore;

namespace Gamebook.Infrastructure.Persistence;

public sealed class EfCharacterSource(IDbContextFactory<GamebookDbContext> dbContextFactory) : ICharacterSource
{
    private readonly IDbContextFactory<GamebookDbContext> dbContextFactory = dbContextFactory;

    public async Task<Result<ImmutableArray<Character>, ReaderError>> LoadCharacters(CancellationToken ct)
    {
        try
        {
            await using var context = await dbContextFactory.CreateDbContextAsync(ct);

            var entities = await context.Characters
                .AsNoTracking()
                .OrderBy(character => character.Name)
                .ToListAsync(ct);

            return Result<ImmutableArray<Character>, ReaderError>.Success(
                [.. entities.SelectMany(MapCharacter)]);
        }
        catch (DbException exception)
        {
            return Result<ImmutableArray<Character>, ReaderError>.Failure(
                new DatabaseFailure(exception.GetBaseException().Message));
        }
    }

    private static IEnumerable<Character> MapCharacter(Entities.CharacterEntity entity) =>
        CharacterName.Create(entity.Name).Match(
            onSuccess: name =>
            [
                new Character(name, NameColor.TryParse(entity.NameColor).Match(color => color, () => NameColor.Default)),
            ],
            onFailure: static _ => Enumerable.Empty<Character>());
}
