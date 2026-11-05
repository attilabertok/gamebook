using System.ComponentModel;
using System.Runtime.CompilerServices;
using Avalonia.Media;
using Gamebook.Domain;

namespace Gamebook.Editor.ViewModels;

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
                    ApplyColor(parsed, raiseColorChanged: true, updateHex: false);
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

    public Avalonia.Media.Color PickerColor
    {
        get => Avalonia.Media.Color.FromRgb(color.R, color.G, color.B);
        set => ApplyColor(NameColor.FromRgb(value.R, value.G, value.B), raiseColorChanged: true, updateHex: true);
    }

    public void SetColor(NameColor value) =>
        ApplyColor(value, raiseColorChanged: false, updateHex: true);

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
            ApplyColor(update(color, (byte)value), raiseColorChanged: true, updateHex: true);
        }
    }

    private void ApplyColor(NameColor value, bool raiseColorChanged, bool updateHex)
    {
        var changed = !value.Equals(color);
        color = value;

        if (updateHex && hex != value.Hex)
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

        if (raiseColorChanged)
        {
            ColorChanged?.Invoke(value);
        }
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
