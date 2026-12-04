using Gamebook.Application.Reading;
using Gamebook.Domain.Characters;
using Gamebook.Domain.Errors;
using Gamebook.Domain.Foundation;

namespace Gamebook.Desktop.Reading.DesignTime;

internal sealed class DesignTimeCharacterSource : ICharacterSource
{
    public Task<Result<ImmutableArray<Character>, ReaderErrorBase>> LoadCharacters(CancellationToken cancellationToken = default) =>
        Task.FromResult(Result<ImmutableArray<Character>, ReaderErrorBase>.Success(ImmutableArray<Character>.Empty));
}
