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
        PersistedColor = character.Color;
        editName = character.Name.Value;
        ColorEditor = new ColorEditorViewModel(character.Color);
        ColorEditor.PropertyChanged += OnEditorPropertyChanged;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public CharacterName Name { get; }

    public ColorEditorViewModel ColorEditor { get; }

    public NameColor PersistedColor { get; private set; }

    public NameColor Color => ColorEditor.Color;

    public bool IsColorPending => !Color.Equals(PersistedColor);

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

    public void Revert() => ColorEditor.SetColor(PersistedColor);

    public void MarkPersisted(NameColor color)
    {
        PersistedColor = color;
        OnPropertyChanged(nameof(PersistedColor));
        OnPropertyChanged(nameof(IsColorPending));
    }

    private void OnEditorPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ColorEditorViewModel.Color))
        {
            NotifyColorChanged();
        }
    }

    private void NotifyColorChanged()
    {
        OnPropertyChanged(nameof(Color));
        OnPropertyChanged(nameof(SwatchBrush));
        OnPropertyChanged(nameof(IsColorPending));
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
