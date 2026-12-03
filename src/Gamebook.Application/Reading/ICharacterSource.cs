using Gamebook.Domain.Characters;
using Gamebook.Domain.Errors;
using Gamebook.Domain.Foundation;

namespace Gamebook.Application.Reading;

public interface ICharacterSource
{
    Task<Result<ImmutableArray<Character>, ReaderError>> LoadCharacters(CancellationToken cancellationToken = default);
}
