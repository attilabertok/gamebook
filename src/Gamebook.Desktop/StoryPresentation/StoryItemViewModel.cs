namespace Gamebook.Desktop.StoryPresentation;

public sealed record StoryItemViewModel(bool IsChoice, ImmutableArray<StoryLineViewModel> Lines)
{
    public UI.CharacterPalette Palette { get; init; } = UI.CharacterPalette.Empty;
}
