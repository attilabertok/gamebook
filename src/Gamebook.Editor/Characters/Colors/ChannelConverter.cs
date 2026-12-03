using System.Globalization;
using Avalonia.Data;
using Avalonia.Data.Converters;

namespace Gamebook.Editor.Characters.Colors;

public sealed class ChannelConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is int channel ? (decimal?)channel : null;

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is decimal channel ? (int)Math.Clamp(channel, -1, 256) : BindingOperations.DoNothing;
}
