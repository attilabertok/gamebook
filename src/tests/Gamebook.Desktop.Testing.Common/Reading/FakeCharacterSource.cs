using System.Collections.Immutable;
using Gamebook.Application.Reading;
using Gamebook.Domain.Characters;
using Gamebook.Domain.Errors;
using Gamebook.Domain.Foundation;

namespace Gamebook.Desktop.Testing.Common.Reading;

internal sealed class FakeCharacterSource : ICharacterSource
{
    private readonly Func<Result<ImmutableArray<Character>, ReaderErrorBase>> load;

    public FakeCharacterSource(params Character[] characters)
        : this(() => Result<ImmutableArray<Character>, ReaderErrorBase>.Success([.. characters]))
    {
    }

    public FakeCharacterSource(Func<Result<ImmutableArray<Character>, ReaderErrorBase>> load)
    {
        this.load = load;
    }

    public int LoadCount { get; private set; }

    public Task<Result<ImmutableArray<Character>, ReaderErrorBase>> LoadCharacters(CancellationToken cancellationToken = default)
    {
        LoadCount++;
        return Task.FromResult(load());
    }
}
