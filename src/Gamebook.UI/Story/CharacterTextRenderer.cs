using System.Collections.Immutable;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using Gamebook.Domain.Characters;

namespace Gamebook.UI.Story;

public static class CharacterTextRenderer
{
    public static void Append(InlineCollection inlines, string text, Action<string>? openCharacter = null)
        => Append(inlines, text, CharacterPalette.Empty, openCharacter, MentionSyntax.Legacy);

    public static void Append(
        InlineCollection inlines,
        string text,
        CharacterPalette palette,
        Action<string>? openCharacter = null,
        MentionSyntax syntax = MentionSyntax.Legacy)
    {
        ArgumentNullException.ThrowIfNull(inlines);
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(palette);
        var rendered = CharacterMentionParser.RenderTextWithSourceOffsets(text, syntax);
        _ = AppendParagraphLine(
            inlines,
            rendered.Text,
            0,
            text.Length,
            rendered.Mentions,
            rendered.SourceToRenderedOffsets,
            0,
            palette,
            openCharacter);
    }

    internal static int AppendParagraphLine(
        InlineCollection inlines,
        string renderedText,
        int sourceStart,
        int sourceEnd,
        ImmutableArray<CharacterMentionOccurrence> mentions,
        ImmutableArray<int> sourceToRenderedOffsets,
        int mentionIndex,
        CharacterPalette palette,
        Action<string>? openCharacter)
    {
        while (mentionIndex < mentions.Length && mentions[mentionIndex].Start < sourceStart)
        {
            mentionIndex++;
        }

        var sourceOffset = sourceStart;
        while (mentionIndex < mentions.Length && mentions[mentionIndex].Start < sourceEnd)
        {
            var mention = mentions[mentionIndex];
            var mentionEnd = mention.Start + mention.Length;
            if (mentionEnd > sourceEnd)
            {
                break;
            }

            AppendLiteral(inlines, renderedText, sourceOffset, mention.Start, sourceToRenderedOffsets);
            AppendMention(inlines, mention, palette, openCharacter);
            sourceOffset = mentionEnd;
            mentionIndex++;
        }

        AppendLiteral(inlines, renderedText, sourceOffset, sourceEnd, sourceToRenderedOffsets);
        return mentionIndex;
    }

    private static void AppendLiteral(
        InlineCollection inlines,
        string renderedText,
        int sourceStart,
        int sourceEnd,
        ImmutableArray<int> sourceToRenderedOffsets)
    {
        var renderedStart = sourceToRenderedOffsets[sourceStart];
        var renderedEnd = sourceToRenderedOffsets[sourceEnd];
        inlines.Add(new Run(renderedText[renderedStart..renderedEnd]));
    }

    private static void AppendMention(
        InlineCollection inlines,
        CharacterMentionOccurrence mention,
        CharacterPalette palette,
        Action<string>? openCharacter)
    {
        var color = palette.Resolve(mention.Name);
        if (mention.Alias is not null && color is null)
        {
            inlines.Add(new Run(mention.DisplayText));
        }
        else if (openCharacter is null)
        {
            var name = new Run(mention.DisplayText) { FontWeight = FontWeight.SemiBold };
            if (color is { } nameColor)
            {
                name.Foreground = CharacterBrush.Create(nameColor);
            }

            inlines.Add(name);
        }
        else
        {
            var link = new CharacterMentionButton(mention.DisplayText, mention.Name, openCharacter);
            if (color is { } linkColor)
            {
                link.Foreground = CharacterBrush.Create(linkColor);
            }

            inlines.Add(new InlineUIContainer { Child = link });
        }
    }
}
