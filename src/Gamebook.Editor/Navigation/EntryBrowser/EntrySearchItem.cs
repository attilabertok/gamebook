using System.Collections.Immutable;
using Gamebook.Domain.Characters;
using Gamebook.Domain.Entries;
using Humanizer;

namespace Gamebook.Editor.Navigation.EntryBrowser;

public sealed record EntrySearchItem(EntryId Id, string Excerpt, bool IsPlaceholder, string SearchContent)
{
    public const int MaximumExcerptLength = 120;

    public ImmutableArray<string> ParagraphTexts { get; private init; } = default;

    public string Identity => Id.FormatForDisplay();

    public static EntrySearchItem From(Entry entry)
    {
        var paragraphs = entry.Paragraphs.Select(paragraph => paragraph.Text).ToImmutableArray();
        var prose = string.Join(Environment.NewLine, paragraphs);
        return new(entry.Id, ExcerptFrom(prose), entry.Paragraphs.IsEmpty, prose)
        {
            ParagraphTexts = paragraphs,
        };
    }

    public EntrySearchItem RenameCharacter(CharacterReferenceRename rename)
    {
        var paragraphs = ParagraphTexts.IsDefault
            ? ImmutableArray.Create(SearchContent)
            : ParagraphTexts;
        var rewrittenParagraphs = paragraphs
            .Select(paragraph => rename.Apply(paragraph).Text)
            .ToImmutableArray();
        var content = ParagraphTexts.IsDefault
            ? rewrittenParagraphs[0]
            : string.Join(Environment.NewLine, rewrittenParagraphs);
        return this with
        {
            SearchContent = content,
            Excerpt = ExcerptFrom(content),
            ParagraphTexts = rewrittenParagraphs,
        };
    }

    public bool Matches(string query) => string.IsNullOrWhiteSpace(query)
        || Identity.Contains(query.Trim(), StringComparison.OrdinalIgnoreCase)
        || SearchContent.Contains(query.Trim(), StringComparison.OrdinalIgnoreCase);

    private static string ExcerptFrom(string prose)
    {
        var normalized = string.Join(" ", prose.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return normalized.Truncate(MaximumExcerptLength);
    }
}
