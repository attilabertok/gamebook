using System.Collections.Immutable;
using Avalonia.Controls.Documents;

namespace Gamebook.UI.Story;

public static class StoryParagraphRenderer
{
    public static void Append(
        InlineCollection inlines,
        ImmutableArray<StoryLinePresentation> lines,
        CharacterPalette palette,
        Action<string>? openCharacter = null)
    {
        ArgumentNullException.ThrowIfNull(inlines);
        ArgumentNullException.ThrowIfNull(palette);
        foreach (var (line, index) in lines.Select((line, index) => (Line: line, Index: index)))
        {
            if (index > 0)
            {
                inlines.Add(new LineBreak());
            }

            AppendSpeaker(inlines, line);
            CharacterTextRenderer.Append(inlines, line.Text, palette, openCharacter);
        }
    }

    private static void AppendSpeaker(InlineCollection inlines, StoryLinePresentation line)
    {
        if (line.Speaker is null)
        {
            return;
        }

        var speaker = new Run($"[{line.Speaker}]: ");
        if (line.SpeakerColor is { } color)
        {
            speaker.Foreground = CharacterBrush.Create(color);
        }

        inlines.Add(speaker);
    }
}
