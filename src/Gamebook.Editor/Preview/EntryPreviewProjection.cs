using System.Collections.Immutable;
using Gamebook.Domain.Characters;
using Gamebook.Editor.Entries;
using Gamebook.UI.Story;

namespace Gamebook.Editor.Preview;

internal static class EntryPreviewProjection
{
    public static EntryPreview Create(
        ImmutableArray<string> paragraphs,
        IEnumerable<ChoiceDraftViewModel> choices,
        CharacterPalette palette) =>
        new(
            paragraphs,
            [
                .. choices.Select(choice => new PreviewChoice(choice.Text, choice.Target))
            ],
            [
                .. paragraphs.Select(paragraph => SpeakerTagParser
                    .Parse(paragraph)
                    .Select(line => new PreviewLine(line.Speaker, line.Text, palette.Resolve(line.Speaker)))
                    .ToImmutableArray())
            ])
        {
            Palette = palette,
        };
}
