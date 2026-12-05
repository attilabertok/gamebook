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
                paragraph.Text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n')
                    .SelectMany((line, lineIndex) => ReferencesForLine(new CharacterReferenceLocation(entry.Id, paragraphIndex, lineIndex), line, syntax))))]);

    public ImmutableArray<CharacterReference> ForName(string name) =>
        [.. References.Where(reference => string.Equals(reference.CharacterName, name, StringComparison.OrdinalIgnoreCase))];

    public CharacterUsageCounts UsageFor(string name)
    {
        var references = ForName(name);
        return new(
            references.Count(reference => reference.Kind == CharacterReferenceKind.Speaker),
            references.Count(reference => reference.Kind == CharacterReferenceKind.Mention));
    }

    private static ImmutableArray<CharacterReference> ReferencesForLine(
        CharacterReferenceLocation location,
        string text,
        MentionSyntax syntax)
    {
        var line = SpeakerTagParser.Parse(text)[0];
        var display = CharacterMentionParser.RenderText(line.Text, syntax);
        var excerpt = display.Length > 120 ? display[..117] + "…" : display;
        var speaker = line.Speaker is { } name
            ? ImmutableArray.Create(new CharacterReference(name, location, CharacterReferenceKind.Speaker, excerpt))
            : [];
        return [.. speaker, .. CharacterMentionParser.Find(line.Text, syntax).Select(mention =>
            new CharacterReference(mention.Name, location, CharacterReferenceKind.Mention, excerpt))];
    }
}
