using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;

namespace Gamebook.UI.Icons;

public sealed class IconLabel : StackPanel
{
    public static readonly StyledProperty<IconSymbol> SymbolProperty =
        AvaloniaProperty.Register<IconLabel, IconSymbol>(nameof(Symbol));

    public static readonly StyledProperty<string?> LabelProperty =
        AvaloniaProperty.Register<IconLabel, string?>(nameof(Label));

    private const double LabelSpacing = 8;
    private readonly SymbolIcon icon = new();
    private readonly TextBlock label = new() { VerticalAlignment = VerticalAlignment.Center, IsVisible = false };

    public IconLabel()
    {
        Orientation = Orientation.Horizontal;
        Spacing = LabelSpacing;
        IsHitTestVisible = false;
        Children.Add(icon);
        Children.Add(label);
        AutomationProperties.SetAccessibilityView(label, AccessibilityView.Raw);
    }

    public IconSymbol Symbol
    {
        get => GetValue(SymbolProperty);
        set => SetValue(SymbolProperty, value);
    }

    public string? Label
    {
        get => GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == SymbolProperty)
        {
            icon.Symbol = Symbol;
        }

        if (change.Property == LabelProperty)
        {
            label.Text = Label;
            label.IsVisible = !string.IsNullOrEmpty(Label);
        }
    }
}
