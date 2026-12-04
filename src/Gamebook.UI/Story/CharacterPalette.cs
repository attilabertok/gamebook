using System.Collections.Immutable;
using Gamebook.Domain.Characters;

namespace Gamebook.UI.Story;

public sealed class CharacterPalette
{
    private readonly Dictionary<string, NameColor> colors;

    public CharacterPalette(IEnumerable<Character> characters)
    {
        ArgumentNullException.ThrowIfNull(characters);

        colors = new Dictionary<string, NameColor>(StringComparer.OrdinalIgnoreCase);
        foreach (var character in characters)
        {
            colors[character.Name.Value] = character.Color;
        }
    }

    public static CharacterPalette Empty { get; } = new(ImmutableArray<Character>.Empty);

    public NameColor? Resolve(string? speaker) =>
        speaker is not null && colors.TryGetValue(speaker, out var color) ? color : null;
}
