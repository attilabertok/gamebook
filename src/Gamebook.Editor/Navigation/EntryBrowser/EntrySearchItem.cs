using Gamebook.Domain.Characters;
using Gamebook.Domain.Entries;

namespace Gamebook.Editor.Navigation.EntryBrowser;

public sealed record EntrySearchItem(EntryId Id, string Excerpt, bool IsPlaceholder, string SearchContent)
{
    public const int MaximumExcerptLength = 120;

    public string Identity => Id.FormatForDisplay();

    public static EntrySearchItem From(Entry entry)
    {
        var prose = string.Join(Environment.NewLine, entry.Paragraphs.Select(paragraph => paragraph.Text));
        return new(entry.Id, ExcerptFrom(prose), entry.Paragraphs.IsEmpty, prose);
    }

    public EntrySearchItem RenameCharacter(CharacterReferenceRename rename)
    {
        var content = rename.Apply(SearchContent).Text;
        return this with { SearchContent = content, Excerpt = ExcerptFrom(content) };
    }

    public bool Matches(string query) => string.IsNullOrWhiteSpace(query)
        || Identity.Contains(query.Trim(), StringComparison.OrdinalIgnoreCase)
        || SearchContent.Contains(query.Trim(), StringComparison.OrdinalIgnoreCase);

    private static string ExcerptFrom(string prose)
    {
        var normalized = string.Join(" ", prose.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return normalized.Length > MaximumExcerptLength ? normalized[..(MaximumExcerptLength - 1)] + "…" : normalized;
    }
}
