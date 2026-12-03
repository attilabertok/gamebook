using System.Collections.Immutable;
using Gamebook.Domain.Characters;
using DrawingColor = System.Drawing.Color;
using DrawingKnownColor = System.Drawing.KnownColor;

namespace Gamebook.UI.Palettes;

public static class NamedColors
{
    public static IReadOnlyList<NamedColor> All { get; } = Enum.GetValues<DrawingKnownColor>()
        .Select(DrawingColor.FromKnownColor)
        .Where(IsOpaqueNonSystemColor)
        .GroupBy(ToNameColor)
        .Select(CreateChoice)
        .OrderBy(choice => choice.Name, StringComparer.Ordinal)
        .ToImmutableArray();

    private static bool IsOpaqueNonSystemColor(DrawingColor color) =>
        !color.IsSystemColor && color.A == byte.MaxValue;

    private static NameColor ToNameColor(DrawingColor color) => NameColor.FromRgb(color.R, color.G, color.B);

    private static NamedColor CreateChoice(IGrouping<NameColor, DrawingColor> colors) =>
        new(string.Join(" / ", colors.Select(color => color.Name).Order(StringComparer.Ordinal)), colors.Key);
}
