using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using Gamebook.Domain;
using Gamebook.UI.Story;

namespace Gamebook.UI;

public static class CharacterTextRenderer
{
    public static void Append(InlineCollection inlines, string text, Action<string>? openCharacter = null)
        => Append(inlines, text, CharacterPalette.Empty, openCharacter);

    public static void Append(InlineCollection inlines, string text, CharacterPalette palette, Action<string>? openCharacter = null)
    {
        ArgumentNullException.ThrowIfNull(inlines);
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(palette);
        var offset = 0;
        foreach (var mention in CharacterMentionParser.Find(text))
        {
            inlines.Add(new Run(CharacterMentionParser.RenderText(text[offset..mention.Start])));
            if (openCharacter is null)
            {
                var name = new Run(mention.Name) { FontWeight = FontWeight.SemiBold };
                if (palette.Resolve(mention.Name) is { } color)
                {
                    name.Foreground = CharacterBrush.Create(color);
                }

                inlines.Add(name);
            }
            else
            {
                var link = new Button
                {
                    Content = mention.Name,
                    Padding = new Thickness(0),
                    Background = Brushes.Transparent,
                    BorderThickness = new Thickness(0),
                };
                if (palette.Resolve(mention.Name) is { } color)
                {
                    link.Foreground = CharacterBrush.Create(color);
                }

                ToolTip.SetTip(link, $"Open character: {mention.Name}");
                link.Click += (_, _) => openCharacter(mention.Name);
                inlines.Add(new InlineUIContainer { Child = link });
            }

            offset = mention.Start + mention.Length;
        }

        inlines.Add(new Run(CharacterMentionParser.RenderText(text[offset..])));
    }
}
