using System.Globalization;
using Avalonia.Data;
using Avalonia.Data.Converters;

namespace Gamebook.Editor.Views;

public sealed class CommandAreaHeightConverter : IValueConverter
{
    private const double MaximumWorkspaceShare = 0.5;

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is double height && double.IsFinite(height) ? Math.Max(0, height) * MaximumWorkspaceShare : double.PositiveInfinity;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => BindingOperations.DoNothing;
}
