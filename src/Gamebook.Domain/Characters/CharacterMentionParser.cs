using System.Collections.Immutable;
using System.Text;

namespace Gamebook.Domain.Characters;

public static class CharacterMentionParser
{
    private enum TokenKind
    {
        Literal,
        Mention,
        Escaped,
    }

    public static ImmutableArray<CharacterMentionOccurrence> Find(string text) =>
        Find(text, MentionSyntax.Legacy);

    public static ImmutableArray<CharacterMentionOccurrence> Find(string text, MentionSyntax syntax) =>
        [.. Scan(text, syntax)
            .Where(token => token.Kind == TokenKind.Mention)
            .Select(token => token.Occurrence!)];

    public static string RenderText(string text) => RenderText(text, MentionSyntax.Legacy);

    public static string RenderText(string text, MentionSyntax syntax)
    {
        var tokens = Scan(text, syntax);
        var rendered = new StringBuilder(text.Length);
        foreach (var token in tokens)
        {
            switch (token.Kind)
            {
                case TokenKind.Literal:
                    rendered.Append(text, token.Start, token.Length);
                    break;
                case TokenKind.Mention:
                    rendered.Append(token.Occurrence!.DisplayText);
                    break;
                case TokenKind.Escaped:
                    rendered.Append(text, token.Start + 1, token.Length - 1);
                    break;
            }
        }

        return rendered.ToString();
    }

    public static (string Text, int Count) Rename(string text, string oldName, string newName)
        => Rename(text, oldName, newName, MentionSyntax.Legacy);

    public static (string Text, int Count) Rename(string text, string oldName, string newName, MentionSyntax syntax)
    {
        var tokens = Scan(text, syntax);
        var rewritten = new StringBuilder(text.Length);
        var count = 0;
        foreach (var token in tokens)
        {
            if (token.Kind != TokenKind.Mention ||
                !string.Equals(token.Occurrence!.Name, oldName, StringComparison.OrdinalIgnoreCase))
            {
                rewritten.Append(text, token.Start, token.Length);
                continue;
            }

            var mention = token.Occurrence;
            rewritten.Append("@[").Append(newName).Append(']');
            if (mention.Alias is not null)
            {
                rewritten.Append('(').Append(mention.Alias).Append(')');
            }

            count++;
        }

        return (Text: rewritten.ToString(), Count: count);
    }

    internal static (string Text, int Count) Rename(string text, CharacterReferenceRename rename) =>
        Rename(text, rename.From.Value, rename.To.Value);

    internal static (string Text, int Count) Rename(string text, CharacterReferenceRename rename, MentionSyntax syntax) =>
        Rename(text, rename.From.Value, rename.To.Value, syntax);

    private static ImmutableArray<ScannedToken> Scan(string text, MentionSyntax syntax)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (syntax is not MentionSyntax.Legacy and not MentionSyntax.Aliases)
        {
            throw new ArgumentOutOfRangeException(nameof(syntax));
        }

        var scanIndex = syntax == MentionSyntax.Aliases ? new ScanIndex(text) : null;
        var tokens = ImmutableArray.CreateBuilder<ScannedToken>();
        var textIndex = 0;
        var literalStart = 0;
        while (textIndex < text.Length)
        {
            if (!TryReadMention(text, textIndex, syntax, scanIndex, out var token, out var nextIndex))
            {
                textIndex = nextIndex;
                continue;
            }

            if (literalStart < textIndex)
            {
                tokens.Add(new ScannedToken(literalStart, textIndex - literalStart, TokenKind.Literal));
            }

            tokens.Add(token);
            textIndex += token.Length;
            literalStart = textIndex;
        }

        if (literalStart < text.Length)
        {
            tokens.Add(new ScannedToken(literalStart, text.Length - literalStart, TokenKind.Literal));
        }

        return tokens.ToImmutable();
    }

    private static bool TryReadMention(
        string text,
        int start,
        MentionSyntax syntax,
        ScanIndex? scanIndex,
        out ScannedToken token,
        out int nextIndex)
    {
        token = default;
        nextIndex = start + 1;
        if (text[start] != '@')
        {
            return false;
        }

        var escaped = start + 1 < text.Length && text[start + 1] == '@';
        var bracketStart = start + (escaped ? 2 : 1);
        if (bracketStart >= text.Length || text[bracketStart] != '[')
        {
            return false;
        }

        var nameStart = bracketStart + 1;
        var closeBracket = nameStart;
        while (closeBracket < text.Length &&
            text[closeBracket] is not '[' and not ']' and not '\r' and not '\n')
        {
            closeBracket++;
        }

        if (closeBracket == nameStart || closeBracket >= text.Length || text[closeBracket] != ']')
        {
            return false;
        }

        var length = closeBracket - start + 1;
        string? alias = null;
        if (syntax == MentionSyntax.Aliases &&
            closeBracket + 1 < text.Length &&
            text[closeBracket + 1] == '(')
        {
            var suffix = ReadAliasSuffix(text, closeBracket + 1, scanIndex!);
            if (suffix.IsValid)
            {
                alias = suffix.Alias;
                length = suffix.End - start;
            }
            else
            {
                token = new ScannedToken(
                    start,
                    suffix.End - start,
                    escaped ? TokenKind.Escaped : TokenKind.Literal);
                nextIndex = suffix.End;
                return true;
            }
        }

        var name = text[nameStart..closeBracket];
        var occurrence = escaped ? null : new CharacterMentionOccurrence(name, start, length, alias);
        token = new ScannedToken(
            start,
            length,
            escaped ? TokenKind.Escaped : TokenKind.Mention,
            occurrence);
        nextIndex = start + length;
        return true;
    }

    private static AliasSuffix ReadAliasSuffix(string text, int openParenthesis, ScanIndex index)
    {
        var aliasStart = openParenthesis + 1;
        var closeParenthesis = index.MatchingCloseAt(openParenthesis);
        if (closeParenthesis < 0)
        {
            return new AliasSuffix(false, index.NextMentionStart(aliasStart), null);
        }

        var isValid = closeParenthesis > aliasStart;
        for (var aliasIndex = aliasStart; aliasIndex < closeParenthesis; aliasIndex++)
        {
            if (text[aliasIndex] is '(' or '\r' or '\n')
            {
                isValid = false;
            }
        }

        var alias = isValid ? text[aliasStart..closeParenthesis] : null;
        return new AliasSuffix(isValid, closeParenthesis + 1, alias);
    }

    private readonly record struct ScannedToken(
        int Start,
        int Length,
        TokenKind Kind,
        CharacterMentionOccurrence? Occurrence = null);

    private readonly record struct AliasSuffix(bool IsValid, int End, string? Alias);

    private sealed class ScanIndex
    {
        private readonly int[] matchingClose;
        private readonly ImmutableArray<int> mentionStarts;
        private int mentionStartIndex;

        public ScanIndex(string text)
        {
            // Build delimiter boundaries and mention starts once for linear recovery.
            matchingClose = new int[text.Length];
            Array.Fill(matchingClose, -1);
            var openParentheses = new Stack<int>();
            var starts = ImmutableArray.CreateBuilder<int>();
            for (var index = 0; index < text.Length; index++)
            {
                if (text[index] == '(')
                {
                    openParentheses.Push(index);
                }
                else if (text[index] == ')' && openParentheses.TryPop(out var openParenthesis))
                {
                    matchingClose[openParenthesis] = index;
                }

                if (text[index] == '@' &&
                    ((index + 1 < text.Length && text[index + 1] == '[') ||
                        (index + 2 < text.Length && text[index + 1] == '@' && text[index + 2] == '[')))
                {
                    starts.Add(index);
                }
            }

            mentionStarts = starts.ToImmutable();
        }

        public int MatchingCloseAt(int openParenthesis) => matchingClose[openParenthesis];

        public int NextMentionStart(int start)
        {
            while (mentionStartIndex < mentionStarts.Length &&
                mentionStarts[mentionStartIndex] < start)
            {
                mentionStartIndex++;
            }

            return mentionStartIndex < mentionStarts.Length
                ? mentionStarts[mentionStartIndex]
                : matchingClose.Length;
        }
    }
}
