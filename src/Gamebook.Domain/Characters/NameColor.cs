using System.Globalization;
using Gamebook.Domain.Foundation;

namespace Gamebook.Domain.Characters;

public readonly record struct NameColor(byte R, byte G, byte B)
{
    public static NameColor Default { get; } = new(255, 179, 0);

    public string Hex => $"#{R:X2}{G:X2}{B:X2}";

    public static NameColor FromRgb(byte r, byte g, byte b) => new(r, g, b);

    public static Option<NameColor> TryParse(string? text)
    {
        var digits = text?.Trim().TrimStart('#');

        if (digits is null || !digits.All(char.IsAsciiHexDigit))
        {
            return Option<NameColor>.None();
        }

        if (digits.Length == 3)
        {
            digits = string.Concat(digits.Select(digit => new string(digit, 2)));
        }

        if (digits.Length != 6)
        {
            return Option<NameColor>.None();
        }

        return Option<NameColor>.Some(new NameColor(Channel(digits, 0), Channel(digits, 2), Channel(digits, 4)));
    }

    private static byte Channel(string digits, int start) =>
        byte.Parse(digits.AsSpan(start, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
}
