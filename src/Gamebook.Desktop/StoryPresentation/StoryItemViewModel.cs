using Gamebook.UI.Story;

namespace Gamebook.Desktop.StoryPresentation;

public sealed record StoryItemViewModel(bool IsChoice, ImmutableArray<StoryLineViewModel> Lines)
{
    public CharacterPalette Palette { get; init; } = CharacterPalette.Empty;
}
