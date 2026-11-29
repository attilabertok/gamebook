using System.Collections.Immutable;

namespace Gamebook.Domain;

public sealed record TranscriptItem(string Text, bool IsChoice)
{
    // Choices and blank spacers are never parsed for speaker tags.
    public ImmutableArray<StoryLine> Lines =>
        IsChoice || string.IsNullOrWhiteSpace(Text)
            ? [new StoryLine(null, Text)]
            : SpeakerTagParser.Parse(Text);

    public static TranscriptItem Prose(Paragraph paragraph) => new(paragraph.Text, IsChoice: false);

    public static TranscriptItem SelectedChoice(Choice choice) => new(choice.Text, IsChoice: true);
}
