using System.ComponentModel;
using Avalonia.Media;
using Gamebook.Domain.Characters;
using Gamebook.Editor.Characters.Colors;
using Gamebook.UI.ViewModels;

namespace Gamebook.Editor.Characters;

public sealed class CharacterItemViewModel : ViewModelBase<CharacterItemViewModel>
{
    private string editName;

    public CharacterItemViewModel(Character character)
        : base(null)
    {
        ArgumentNullException.ThrowIfNull(character);

        Name = character.Name;
        PersistedColor = character.Color;
        editName = character.Name.Value;
        ColorEditor = new ColorEditorViewModel(character.Color);
        ColorEditor.PropertyChanged += OnEditorPropertyChanged;
    }

    public CharacterName Name { get; }

    public string PreviewText => $"[{Name.Value}]: Example dialogue";

    public ColorEditorViewModel ColorEditor { get; }

    public NameColor PersistedColor { get; private set; }

    public NameColor Color => ColorEditor.Color;

    public bool IsColorPending => !Color.Equals(PersistedColor);

    public bool HasPendingColour => IsColorPending || !string.IsNullOrWhiteSpace(ColorEditor.HexError);

    public bool CanApplyColour => IsColorPending && string.IsNullOrWhiteSpace(ColorEditor.HexError);

    public IBrush SwatchBrush => new SolidColorBrush(Avalonia.Media.Color.FromRgb(Color.R, Color.G, Color.B));

    public string EditName
    {
        get => editName;
        set => SetProperty(ref editName, value ?? string.Empty);
    }

    public void Revert() => ColorEditor.SetColor(PersistedColor);

    public void MarkPersisted(NameColor color)
    {
        PersistedColor = color;
        OnPropertyChanged(nameof(PersistedColor));
        OnPropertyChanged(nameof(IsColorPending));
        OnPropertyChanged(nameof(HasPendingColour));
        OnPropertyChanged(nameof(CanApplyColour));
    }

    private void OnEditorPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ColorEditorViewModel.Color))
        {
            NotifyColorChanged();
        }

        OnPropertyChanged(nameof(HasPendingColour));
        OnPropertyChanged(nameof(CanApplyColour));
    }

    private void NotifyColorChanged()
    {
        OnPropertyChanged(nameof(Color));
        OnPropertyChanged(nameof(SwatchBrush));
        OnPropertyChanged(nameof(IsColorPending));
    }
}
