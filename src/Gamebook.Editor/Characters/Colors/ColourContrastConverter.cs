using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;
using Gamebook.Domain.Characters;

namespace Gamebook.Editor.Characters.Colors;

public sealed class ColourContrastConverter : IMultiValueConverter
{
    private const double MinimumTextContrast = 4.5;
    private const double LuminanceOffset = 0.05;

    public static string Warning(NameColor foreground, IBrush background)
    {
        if (background is not ISolidColorBrush solid)
        {
            return string.Empty;
        }

        var text = Luminance(foreground.R, foreground.G, foreground.B);
        var surface = Luminance(solid.Color.R, solid.Color.G, solid.Color.B);
        var contrast = (Math.Max(text, surface) + LuminanceOffset) / (Math.Min(text, surface) + LuminanceOffset);
        return contrast < MinimumTextContrast
            ? "This colour may be hard to read against the current background. You can still apply it; names also appear as text."
            : string.Empty;
    }

    public object Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture) =>
        values.Count == 2 && values[0] is NameColor colour && values[1] is IBrush background
            ? Warning(colour, background)
            : string.Empty;

    private static double Luminance(byte red, byte green, byte blue) =>
        (0.2126 * LinearChannel(red)) + (0.7152 * LinearChannel(green)) + (0.0722 * LinearChannel(blue));

    private static double LinearChannel(byte channel)
    {
        var normalized = channel / (double)byte.MaxValue;
        return normalized <= 0.04045 ? normalized / 12.92 : Math.Pow((normalized + 0.055) / 1.055, 2.4);
    }
}
