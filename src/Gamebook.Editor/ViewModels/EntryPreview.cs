using System.Collections.Immutable;

namespace Gamebook.Editor.ViewModels;

public sealed record EntryPreview(
    ImmutableArray<string> Paragraphs,
    ImmutableArray<PreviewChoice> Choices,
    ImmutableArray<ImmutableArray<PreviewLine>> Lines)
{
    public Gamebook.UI.CharacterPalette Palette { get; init; } = Gamebook.UI.CharacterPalette.Empty;
}
