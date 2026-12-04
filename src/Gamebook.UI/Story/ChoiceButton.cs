using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;

namespace Gamebook.UI.Story;

public sealed class ChoiceButton : Button
{
    public static readonly StyledProperty<string> ChoiceTextProperty =
        AvaloniaProperty.Register<ChoiceButton, string>(nameof(ChoiceText), string.Empty);

    public static readonly StyledProperty<CharacterPalette> PaletteProperty =
        AvaloniaProperty.Register<ChoiceButton, CharacterPalette>(nameof(Palette), CharacterPalette.Empty);

    private readonly TextBlock label = new() { TextWrapping = TextWrapping.Wrap };

    public ChoiceButton() => Content = label;

    public string ChoiceText
    {
        get => GetValue(ChoiceTextProperty);
        set => SetValue(ChoiceTextProperty, value);
    }

    public CharacterPalette Palette
    {
        get => GetValue(PaletteProperty);
        set => SetValue(PaletteProperty, value);
    }

    protected override Type StyleKeyOverride => typeof(Button);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ChoiceTextProperty || change.Property == PaletteProperty)
        {
            var inlines = label.Inlines ??= [];
            inlines.Clear();
            CharacterTextRenderer.Append(inlines, ChoiceText ?? string.Empty, Palette ?? CharacterPalette.Empty);
            AutomationProperties.SetName(this, inlines.Text);
        }
    }
}
