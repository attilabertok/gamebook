using System.ComponentModel;
using System.Runtime.CompilerServices;
using Avalonia.Media;
using Gamebook.Domain;

namespace Gamebook.Editor.ViewModels;

public sealed class CharacterItemViewModel : INotifyPropertyChanged
{
    private string editName;

    public CharacterItemViewModel(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);

        Name = character.Name;
        Color = character.Color;
        editName = character.Name.Value;
        ColorEditor = new ColorEditorViewModel(character.Color);
        ColorEditor.ColorChanged += OnEditorColorChanged;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public event Action<CharacterItemViewModel, NameColor>? ColorChanged;

    public CharacterName Name { get; }

    public ColorEditorViewModel ColorEditor { get; }

    public NameColor Color { get; private set; }

    public IBrush SwatchBrush => new SolidColorBrush(Avalonia.Media.Color.FromRgb(Color.R, Color.G, Color.B));

    public string EditName
    {
        get => editName;
        set
        {
            var text = value ?? string.Empty;
            if (editName != text)
            {
                editName = text;
                OnPropertyChanged();
            }
        }
    }

    private void OnEditorColorChanged(NameColor color)
    {
        Color = color;
        OnPropertyChanged(nameof(Color));
        OnPropertyChanged(nameof(SwatchBrush));
        ColorChanged?.Invoke(this, color);
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
