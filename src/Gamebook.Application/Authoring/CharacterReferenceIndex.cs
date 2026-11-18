using Gamebook.Domain;

namespace Gamebook.Application.Authoring;

public sealed record CharacterReferenceIndex(ImmutableArray<CharacterReference> References)
{
    public static CharacterReferenceIndex Empty { get; } = new([]);

    public static CharacterReferenceIndex Build(IEnumerable<Entry> entries) => new(
        [.. entries.OrderBy(entry => entry.Id.Format(), StringComparer.Ordinal)
            .SelectMany(entry => entry.Paragraphs.SelectMany((paragraph, paragraphIndex) =>
                paragraph.Text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n')
                    .SelectMany((line, lineIndex) => ReferencesForLine(entry.Id, paragraphIndex, lineIndex, line))))]);

    public ImmutableArray<CharacterReference> ForName(string name) =>
        [.. References.Where(reference => string.Equals(reference.CharacterName, name, StringComparison.OrdinalIgnoreCase))];

    public CharacterUsageCounts UsageFor(string name)
    {
        var references = ForName(name);
        return new(
            references.Count(reference => reference.Kind == CharacterReferenceKind.Speaker),
            references.Count(reference => reference.Kind == CharacterReferenceKind.Mention));
    }

    private static ImmutableArray<CharacterReference> ReferencesForLine(Gamebook.Domain.Ids.EntryId id, int paragraphIndex, int lineIndex, string text)
    {
        var line = SpeakerTagParser.Parse(text)[0];
        var display = CharacterMentionParser.RenderText(line.Text);
        var excerpt = display.Length > 120 ? display[..117] + "…" : display;
        var speaker = line.Speaker is { } name
            ? ImmutableArray.Create(new CharacterReference(name, id, paragraphIndex, lineIndex, CharacterReferenceKind.Speaker, excerpt))
            : [];
        return [.. speaker, .. CharacterMentionParser.Find(line.Text).Select(mention =>
            new CharacterReference(mention.Name, id, paragraphIndex, lineIndex, CharacterReferenceKind.Mention, excerpt))];
    }
}
