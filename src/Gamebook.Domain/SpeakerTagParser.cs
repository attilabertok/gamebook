using System.Collections.Immutable;
using System.Text.RegularExpressions;

namespace Gamebook.Domain;

public static partial class SpeakerTagParser
{
    public static ImmutableArray<StoryLine> Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        return [.. SplitLines(text).Select(ParseLine)];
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

        return SpeakerNames(text, distinct: false).Count(speaker => string.Equals(speaker, name, StringComparison.OrdinalIgnoreCase));
    }

    public static ImmutableArray<string> SpeakerNames(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        return [.. SpeakerNames(text, distinct: true)];
    }

    [GeneratedRegex(@"^\[([^\]\r\n]+)\]:[ ]?", RegexOptions.Multiline)]
    private static partial Regex Tag();

    private static IEnumerable<string> SpeakerNames(string text, bool distinct)
    {
        var names = Tag().Matches(text).Select(match => match.Groups[1].Value);

        return distinct ? names.Distinct(StringComparer.OrdinalIgnoreCase) : names;
    }

    private static string[] SplitLines(string text) => text.Split(["\r\n", "\n"], StringSplitOptions.None);

    private static StoryLine ParseLine(string line)
    {
        var match = Tag().Match(line);

        return match.Success
            ? new StoryLine(match.Groups[1].Value, line[match.Length..])
            : new StoryLine(null, line);
    }
}
