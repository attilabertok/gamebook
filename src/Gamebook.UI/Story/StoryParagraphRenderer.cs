using System.Collections.Immutable;
using Avalonia.Controls.Documents;
using Gamebook.Domain.Characters;

namespace Gamebook.UI.Story;

public static class StoryParagraphRenderer
{
    public static void Append(
        InlineCollection inlines,
        ImmutableArray<StoryLinePresentation> lines,
        CharacterPalette palette,
        Action<string>? openCharacter = null,
        MentionSyntax syntax = MentionSyntax.Legacy,
        string? sourceText = null)
    {
        ArgumentNullException.ThrowIfNull(inlines);
        ArgumentNullException.ThrowIfNull(palette);
        var paragraphText = sourceText ?? string.Join("\n", lines.Select(line => line.Text));
        var rendered = CharacterMentionParser.RenderTextWithSourceOffsets(paragraphText, syntax);
        var sourceLines = SpeakerTagParser.ParseWithOffsets(paragraphText);
        var nextSourceStart = 0;
        var mentionIndex = 0;
        foreach (var (line, index) in lines.Select((line, index) => (Line: line, Index: index)))
        {
            if (index > 0)
            {
                inlines.Add(new LineBreak());
            }

            AppendSpeaker(inlines, line);
            var sourceStart = index < sourceLines.Length &&
                sourceLines[index].Line.Speaker == line.Speaker &&
                sourceLines[index].Line.Text == line.Text
                    ? sourceLines[index].SourceStart
                    : nextSourceStart;
            var sourceEnd = sourceStart + line.Text.Length;
            mentionIndex = CharacterTextRenderer.AppendParagraphLine(
                inlines,
                rendered.Text,
                sourceStart,
                sourceEnd,
                rendered.Mentions,
                rendered.SourceToRenderedOffsets,
                mentionIndex,
                palette,
                openCharacter);
            nextSourceStart = sourceEnd + 1;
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
