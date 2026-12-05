using System.Collections.Immutable;
using Gamebook.Domain.Characters;
using Gamebook.UI.Story;

namespace Gamebook.Editor.Preview;

public sealed record EntryPreview(
    ImmutableArray<string> Paragraphs,
    ImmutableArray<PreviewChoice> Choices,
    ImmutableArray<ImmutableArray<PreviewLine>> Lines)
{
    public CharacterPalette Palette { get; init; } = CharacterPalette.Empty;

    public MentionSyntax Syntax { get; init; } = MentionSyntax.Legacy;
}
