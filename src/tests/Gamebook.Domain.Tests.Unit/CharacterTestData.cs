using Gamebook.Domain.Characters;

namespace Gamebook.Domain.Tests;

internal static class CharacterTestData
{
    public static CharacterName Name(string text) =>
        CharacterName.Create(text).Match(name => name, error => throw new InvalidOperationException(error.ToString()));
}
