using Avalonia.Media;
using Gamebook.Domain;

namespace Gamebook.UI.Story;

internal static class CharacterBrush
{
    public static IBrush Create(NameColor color) =>
        new SolidColorBrush(Color.FromRgb(color.R, color.G, color.B));
}
