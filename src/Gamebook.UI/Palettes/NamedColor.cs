using Avalonia.Media;
using Avalonia.Media.Immutable;
using Gamebook.Domain.Characters;

namespace Gamebook.UI.Palettes;

public sealed class NamedColor(string name, NameColor color)
{
    public string Name { get; } = name;

    public NameColor Color { get; } = color;

    public IImmutableSolidColorBrush SwatchBrush { get; } =
        new ImmutableSolidColorBrush(Avalonia.Media.Color.FromRgb(color.R, color.G, color.B));

    public override string ToString() => Name;
}
