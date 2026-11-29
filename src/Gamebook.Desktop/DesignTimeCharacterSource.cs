using Gamebook.Application;
using Gamebook.Domain;
using Gamebook.Domain.Errors;
using Gamebook.Domain.Foundation;

namespace Gamebook.Desktop;

internal sealed class DesignTimeCharacterSource : ICharacterSource
{
    public Task<Result<ImmutableArray<Character>, ReaderError>> LoadCharacters(CancellationToken cancellationToken = default) =>
        Task.FromResult(Result<ImmutableArray<Character>, ReaderError>.Success(ImmutableArray<Character>.Empty));
}
