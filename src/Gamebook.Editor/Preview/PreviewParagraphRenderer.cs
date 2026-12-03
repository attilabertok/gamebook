using System.Collections.Immutable;
using Avalonia.Controls;
using Avalonia.Media;
using Gamebook.UI;
using Gamebook.UI.Story;

namespace Gamebook.Editor.Preview;

internal static class PreviewParagraphRenderer
{
    public static TextBlock Create(ImmutableArray<PreviewLine> lines, CharacterPalette palette, Action<string>? openCharacter = null)
    {
        var block = new TextBlock { TextWrapping = TextWrapping.Wrap };
        StoryParagraphRenderer.Append(
            block.Inlines ??= [],
            [.. lines.Select(line => new StoryLinePresentation(line.Speaker, line.Text, line.Color))],
            palette,
            openCharacter);
        return block;
    }
}
