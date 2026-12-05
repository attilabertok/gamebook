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
        var offset = 0;
        foreach (var mention in CharacterMentionParser.Find(text, syntax))
        {
            inlines.Add(new Run(CharacterMentionParser.RenderText(text[offset..mention.Start], syntax)));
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

            offset = mention.Start + mention.Length;
        }

        inlines.Add(new Run(CharacterMentionParser.RenderText(text[offset..], syntax)));
    }
}
