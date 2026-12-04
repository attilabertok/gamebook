using Gamebook.Domain.Characters;

namespace Gamebook.Domain.Tests.Characters;

internal static class CharacterTestData
{
    public static CharacterName Name(string text) =>
        CharacterName.Create(text).Match(name => name, error => throw new InvalidOperationException(error.ToString()));
}
