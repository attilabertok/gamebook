using Gamebook.Domain.Characters;
using Gamebook.Domain.Foundation;
using Gamebook.Domain.Reading;
using Gamebook.UI.Story;

namespace Gamebook.Desktop.StoryPresentation;

public static class ReaderStoryProjection
{
    public static ReaderStoryPresentation Build(
        ReadingFrame frame,
        CharacterPalette palette,
        MentionSyntax syntax = MentionSyntax.Legacy) =>
        new(
            [.. frame.Story.Select(item => new StoryItemViewModel(
                item.IsChoice,
                [.. item.Lines.Select(line => new StoryLineViewModel(line.Speaker, line.Text, palette.Resolve(line.Speaker)))])
            {
                SourceText = item.Text,
                Palette = palette,
                Syntax = syntax,
            })],
            CurrentPassageStart(frame));

    private static Option<int> CurrentPassageStart(ReadingFrame frame) =>
        HasCurrentParagraph(frame)
            ? Option<int>.Some(frame.Trail.Take(frame.Trail.Length - 1)
                .Select((entry, index) => entry.Paragraphs.Length + 1 + (index < frame.Selections.Length ? 1 : 0)).Sum())
            : Option<int>.None();

    private static bool HasCurrentParagraph(ReadingFrame frame) =>
        !frame.Trail.IsEmpty && !frame.Trail[^1].Paragraphs.IsEmpty;
}
