using System.Collections.Immutable;
using System.Text.RegularExpressions;

namespace Gamebook.Domain.Characters;

public static partial class SpeakerTagParser
{
    public static ImmutableArray<StoryLine> Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        return [.. SplitLines(text).Select(ParseLine)];
    }

    public static ImmutableArray<(StoryLine Line, int SourceStart)> ParseWithOffsets(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var lines = ImmutableArray.CreateBuilder<(StoryLine Line, int SourceStart)>();
        var lineStart = 0;
        while (lineStart <= text.Length)
        {
            var lineEnd = lineStart;
            while (lineEnd < text.Length && text[lineEnd] is not '\r' and not '\n')
            {
                lineEnd++;
            }

            var line = text[lineStart..lineEnd];
            var match = Tag().Match(line);
            lines.Add(match.Success
                ? (Line: new StoryLine(match.Groups[1].Value, line[match.Length..]), SourceStart: lineStart + match.Length)
                : (Line: new StoryLine(null, line), SourceStart: lineStart));

            if (lineEnd == text.Length)
            {
                break;
            }

            lineStart = lineEnd + (text[lineEnd] == '\r' && lineEnd + 1 < text.Length && text[lineEnd + 1] == '\n' ? 2 : 1);
        }

        return lines.ToImmutable();
    }

    public static (string Text, int Count) Rename(string text, string oldName, string newName)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(oldName);
        ArgumentNullException.ThrowIfNull(newName);

        var count = 0;
        var result = Tag().Replace(text, match =>
        {
            if (!string.Equals(match.Groups[1].Value, oldName, StringComparison.OrdinalIgnoreCase))
            {
                return match.Value;
            }

            count++;
            return $"[{newName}]:{match.Value[(match.Groups[1].Length + 3)..]}";
        });

        return (Text: result, Count: count);
    }

    public static int CountLines(string text, string name)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(name);

        return MatchedNames(text).Count(speaker => string.Equals(speaker, name, StringComparison.OrdinalIgnoreCase));
    }

    public static ImmutableArray<string> SpeakerNames(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        return [.. MatchedNames(text).Distinct(StringComparer.OrdinalIgnoreCase)];
    }

    internal static (string Text, int Count) Rename(string text, CharacterReferenceRename rename) =>
        Rename(text, rename.From.Value, rename.To.Value);

    internal static ImmutableArray<(int Start, int Length)> FindRenameSpans(
        string text,
        CharacterReferenceRename rename)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(rename);

        return [.. Tag().Matches(text)
            .Where(match => string.Equals(match.Groups[1].Value, rename.From.Value, StringComparison.OrdinalIgnoreCase))
            .Select(match => (Start: match.Groups[1].Index, Length: match.Groups[1].Length))];
    }

    [GeneratedRegex(@"(?:\A|(?<=[\r\n]))\[([^\]\r\n]+)\]:[ ]?", RegexOptions.Multiline)]
    private static partial Regex Tag();

    private static IEnumerable<string> MatchedNames(string text) =>
        Tag().Matches(text).Select(match => match.Groups[1].Value);

    private static string[] SplitLines(string text) => text.Split(["\r\n", "\n", "\r"], StringSplitOptions.None);

    private static StoryLine ParseLine(string line)
    {
        var match = Tag().Match(line);

        return match.Success
            ? new StoryLine(match.Groups[1].Value, line[match.Length..])
            : new StoryLine(null, line);
    }
}
