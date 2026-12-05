using System.Text;

namespace Gamebook.Domain.Characters;

public sealed record CharacterReferenceRename(CharacterName From, CharacterName To, MentionSyntax Syntax = MentionSyntax.Legacy)
{
    public (string Text, int Count) Apply(string text) =>
        Apply(text, Syntax);

    public (string Text, int Count) Apply(string text, MentionSyntax syntax)
    {
        ArgumentNullException.ThrowIfNull(text);

        var replacements = new List<Replacement>();
        var speakerSpans = SpeakerTagParser.FindRenameSpans(text, this);
        replacements.AddRange(speakerSpans.Select(span => new Replacement(span.Start, span.Length, To.Value)));

        foreach (var mention in CharacterMentionParser.Find(text, syntax))
        {
            if (string.Equals(mention.Name, From.Value, StringComparison.OrdinalIgnoreCase))
            {
                var renamedMention = $"@[{To.Value}]";
                if (mention.Alias is { } alias)
                {
                    renamedMention += $"({alias})";
                }

                replacements.Add(new Replacement(mention.Start, mention.Length, renamedMention));
            }
        }

        var rewritten = new StringBuilder(text.Length);
        var sourceIndex = 0;
        var count = 0;
        foreach (var replacement in replacements.OrderBy(item => item.Start))
        {
            if (replacement.Start < sourceIndex)
            {
                continue;
            }

            rewritten.Append(text, sourceIndex, replacement.Start - sourceIndex);
            rewritten.Append(replacement.Text);
            sourceIndex = replacement.Start + replacement.Length;
            count++;
        }

        rewritten.Append(text, sourceIndex, text.Length - sourceIndex);
        return (Text: rewritten.ToString(), Count: count);
    }

    private readonly record struct Replacement(int Start, int Length, string Text);
}
