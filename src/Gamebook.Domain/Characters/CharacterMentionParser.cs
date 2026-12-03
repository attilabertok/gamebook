using System.Collections.Immutable;
using System.Text.RegularExpressions;

namespace Gamebook.Domain.Characters;

public static partial class CharacterMentionParser
{
    public static ImmutableArray<CharacterMentionOccurrence> Find(string text) =>
        [.. Token().Matches(text)
            .Where(IsExplicitReference)
            .Select(match => new CharacterMentionOccurrence(match.Groups[1].Value, match.Index, match.Length))];

    public static string RenderText(string text) => Token().Replace(text, match =>
        match.Value.StartsWith("@@", StringComparison.Ordinal) ? match.Value[1..] : match.Groups[1].Value);

    public static (string Text, int Count) Rename(string text, string oldName, string newName)
    {
        var references = Find(text).Count(mention => string.Equals(mention.Name, oldName, StringComparison.OrdinalIgnoreCase));
        var rewritten = Token().Replace(text, match =>
            IsReferenceTo(match, oldName)
                ? $"@[{newName}]"
                : match.Value);
        return (Text: rewritten, Count: references);
    }

    internal static (string Text, int Count) Rename(string text, CharacterReferenceRename rename) =>
        Rename(text, rename.From.Value, rename.To.Value);

    [GeneratedRegex(@"@@?\[([^\[\]\r\n]+)\]")]
    private static partial Regex Token();

    private static bool IsExplicitReference(Match match) => !match.Value.StartsWith("@@", StringComparison.Ordinal);

    private static bool IsReferenceTo(Match match, string name) =>
        IsExplicitReference(match) && string.Equals(match.Groups[1].Value, name, StringComparison.OrdinalIgnoreCase);
}
