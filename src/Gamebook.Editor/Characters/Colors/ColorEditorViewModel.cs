using System.ComponentModel;
using System.Runtime.CompilerServices;
using Avalonia.Media;
using Gamebook.Domain.Characters;
using Gamebook.UI.Palettes;

namespace Gamebook.Editor.Characters.Colors;

public sealed class ColorEditorViewModel : INotifyPropertyChanged
{
    private NameColor color;
    private string hex;
    private string hexError = string.Empty;

    public ColorEditorViewModel(NameColor initial)
    {
        color = initial;
        hex = initial.Hex;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public event Action<NameColor>? ColorChanged;

    public NameColor Color => color;

    public IReadOnlyList<NamedColor> KnownColors => NamedColors.All;

    public NamedColor? SelectedKnownColor
    {
        get => string.IsNullOrEmpty(HexError) ? KnownColors.FirstOrDefault(choice => choice.Color == color) : null;
        set
        {
            if (value is { } choice && ShouldSelectKnownColor(choice))
            {
                ApplyColor(choice.Color, ColorChangeNotification.Raise, HexTextUpdate.Replace);
            }
        }
    }

    public string Hex
    {
        get => hex;
        set
        {
            hex = value ?? string.Empty;
            OnPropertyChanged();

            NameColor.TryParse(hex).Match(
                onSome: parsed =>
                {
                    HexError = string.Empty;
                    ApplyColor(parsed, ColorChangeNotification.Raise, HexTextUpdate.Preserve);
                    return true;
                },
                onNone: () =>
                {
                    HexError = "Enter a colour such as #FFB300.";
                    return false;
                });
        }
    }

    public string HexError
    {
        get => hexError;
        private set
        {
            if (hexError != value)
            {
                hexError = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(SelectedKnownColor));
            }
        }
    }

    public int R
    {
        get => color.R;
        set => SetChannel(value, color.R, static (c, v) => c with { R = v });
    }

    public int G
    {
        get => color.G;
        set => SetChannel(value, color.G, static (c, v) => c with { G = v });
    }

    public int B
    {
        get => color.B;
        set => SetChannel(value, color.B, static (c, v) => c with { B = v });
    }

    public Color PickerColor
    {
        get => Avalonia.Media.Color.FromRgb(color.R, color.G, color.B);
        set => ApplyColor(NameColor.FromRgb(value.R, value.G, value.B), ColorChangeNotification.Raise, HexTextUpdate.Replace);
    }

    public void SetColor(NameColor value) =>
        ApplyColor(value, ColorChangeNotification.Suppress, HexTextUpdate.Replace);

    private void SetChannel(int value, byte current, Func<NameColor, byte, NameColor> update)
    {
        if (value is < 0 or > 255)
        {
            OnPropertyChanged(nameof(R));
            OnPropertyChanged(nameof(G));
            OnPropertyChanged(nameof(B));
            return;
        }

        if (value != current)
        {
            ApplyColor(update(color, (byte)value), ColorChangeNotification.Raise, HexTextUpdate.Replace);
        }
    }

    private void ApplyColor(NameColor value, ColorChangeNotification notification, HexTextUpdate hexUpdate)
    {
        var changed = !value.Equals(color);
        color = value;

        if (ShouldReplaceHex(hexUpdate, value))
        {
            hex = value.Hex;
            HexError = string.Empty;
            OnPropertyChanged(nameof(Hex));
        }

        if (!changed)
        {
            return;
        }

        OnPropertyChanged(nameof(R));
        OnPropertyChanged(nameof(G));
        OnPropertyChanged(nameof(B));
        OnPropertyChanged(nameof(PickerColor));
        OnPropertyChanged(nameof(Color));
        OnPropertyChanged(nameof(SelectedKnownColor));

        if (notification == ColorChangeNotification.Raise)
        {
            ColorChanged?.Invoke(value);
        }
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

    private bool ShouldReplaceHex(HexTextUpdate update, NameColor value) => update == HexTextUpdate.Replace && hex != value.Hex;

    private bool ShouldSelectKnownColor(NamedColor choice) => choice.Color != color || !string.IsNullOrEmpty(HexError);
}
