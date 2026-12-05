using Gamebook.Domain.Characters;
using Gamebook.UI.Story;

namespace Gamebook.Desktop.StoryPresentation;

public sealed record StoryItemViewModel(bool IsChoice, ImmutableArray<StoryLineViewModel> Lines)
{
    public string SourceText { get; init; } = string.Join("\n", Lines.Select(line => line.Text));

    public CharacterPalette Palette { get; init; } = CharacterPalette.Empty;

    public MentionSyntax Syntax { get; init; } = MentionSyntax.Legacy;
}
