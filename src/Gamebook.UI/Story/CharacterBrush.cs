using Avalonia.Media;
using Gamebook.Domain.Characters;

namespace Gamebook.UI.Story;

internal static class CharacterBrush
{
    public static IBrush Create(NameColor color) =>
        new SolidColorBrush(Color.FromRgb(color.R, color.G, color.B));
}
