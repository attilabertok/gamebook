using Gamebook.Domain.Characters;
using Gamebook.Domain.Entries;

namespace Gamebook.Application.Authoring.Characters;

public sealed record CharacterReferenceIndex(ImmutableArray<CharacterReference> References)
{
    public static CharacterReferenceIndex Empty { get; } = new([]);

    public static CharacterReferenceIndex Build(IEnumerable<Entry> entries) =>
        Build(entries, MentionSyntax.Legacy);

    public static CharacterReferenceIndex Build(IEnumerable<Entry> entries, MentionSyntax syntax) => new(
        [.. entries.OrderBy(entry => entry.Id.Format(), StringComparer.Ordinal)
            .SelectMany(entry => entry.Paragraphs.SelectMany((paragraph, paragraphIndex) =>
                ReferencesForParagraph(entry.Id, paragraphIndex, paragraph.Text, syntax)))]);

    public ImmutableArray<CharacterReference> ForName(string name) =>
        [.. References.Where(reference => string.Equals(reference.CharacterName, name, StringComparison.OrdinalIgnoreCase))];

    public CharacterUsageCounts UsageFor(string name)
    {
        var references = ForName(name);
        return new(
            references.Count(reference => reference.Kind == CharacterReferenceKind.Speaker),
            references.Count(reference => reference.Kind == CharacterReferenceKind.Mention));
    }

    private static ImmutableArray<CharacterReference> ReferencesForParagraph(
        EntryId entryId,
        int paragraphIndex,
        string text,
        MentionSyntax syntax)
    {
        var normalized = text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        var lines = normalized.Split('\n');
        var (renderedText, mentions, sourceToRenderedOffsets) =
            CharacterMentionParser.RenderTextWithSourceOffsets(normalized, syntax);
        var renderedLines = renderedText.Split('\n');
        var references = ImmutableArray.CreateBuilder<CharacterReference>();
        var mentionIndex = 0;
        var lineStart = 0;

        for (var lineIndex = 0; lineIndex < lines.Length; lineIndex++)
        {
            var lineText = lines[lineIndex];
            var lineEnd = lineStart + lineText.Length;
            var location = new CharacterReferenceLocation(entryId, paragraphIndex, lineIndex);
            var line = SpeakerTagParser.Parse(lineText)[0];
            var sourceDisplayStart = line.Speaker is null ? 0 : lineText.Length - line.Text.Length;
            var renderedLine = renderedLines[lineIndex];
            var renderedLineStart = sourceToRenderedOffsets[lineStart];
            var displayStart = sourceToRenderedOffsets[lineStart + sourceDisplayStart] - renderedLineStart;
            var display = renderedLine[displayStart..];
            var excerpt = display.Length > 120 ? display[..117] + "…" : display;

            if (line.Speaker is { } speaker)
            {
                references.Add(new CharacterReference(speaker, location, CharacterReferenceKind.Speaker, excerpt));
            }

            while (mentionIndex < mentions.Length && mentions[mentionIndex].Start < lineStart)
            {
                mentionIndex++;
            }

            while (mentionIndex < mentions.Length && mentions[mentionIndex].Start < lineEnd)
            {
                references.Add(new CharacterReference(
                    mentions[mentionIndex].Name,
                    location,
                    CharacterReferenceKind.Mention,
                    excerpt));
                mentionIndex++;
            }

            lineStart = lineEnd + 1;
        }

        return references.ToImmutable();
    }
}
