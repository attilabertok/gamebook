using Avalonia;
using Avalonia.Automation;
using Avalonia.Layout;
using Optris.Icons.Avalonia;
using Optris.Icons.Avalonia.FontAwesome;

namespace Gamebook.UI.Icons;

public sealed class SymbolIcon : Icon
{
    public static readonly StyledProperty<IconSymbol> SymbolProperty =
        AvaloniaProperty.Register<SymbolIcon, IconSymbol>(nameof(Symbol));

    static SymbolIcon()
    {
        IconProvider.Current.Register<FontAwesomeIconProvider>();
        SymbolProperty.Changed.AddClassHandler<SymbolIcon>((icon, _) => icon.Value = IconNames.Resolve(icon.Symbol));
    }

    public SymbolIcon()
    {
        Focusable = false;
        IsHitTestVisible = false;
        VerticalAlignment = VerticalAlignment.Center;
        AutomationProperties.SetAccessibilityView(this, AccessibilityView.Raw);
    }

    public IconSymbol Symbol
    {
        get => GetValue(SymbolProperty);
        set => SetValue(SymbolProperty, value);
    }
}
