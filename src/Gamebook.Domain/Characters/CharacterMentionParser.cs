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

        var tokens = ImmutableArray.CreateBuilder<ScannedToken>();
        var index = 0;
        var literalStart = 0;
        while (index < text.Length)
        {
            if (!TryReadMention(text, index, syntax, out var token, out var nextIndex))
            {
                index = nextIndex;
                continue;
            }

            if (literalStart < index)
            {
                tokens.Add(new ScannedToken(literalStart, index - literalStart, TokenKind.Literal));
            }

            tokens.Add(token);
            index += token.Length;
            literalStart = index;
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
            var suffix = ReadAliasSuffix(text, closeBracket + 1);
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

    private static AliasSuffix ReadAliasSuffix(string text, int openParenthesis)
    {
        var aliasStart = openParenthesis + 1;
        var depth = 1;
        var isValid = true;
        for (var index = aliasStart; index < text.Length; index++)
        {
            switch (text[index])
            {
                case '(':
                    depth++;
                    isValid = false;
                    break;
                case ')':
                    depth--;
                    if (depth == 0)
                    {
                        isValid &= index > aliasStart;
                        var alias = isValid ? text[aliasStart..index] : null;
                        return new AliasSuffix(isValid, index + 1, alias);
                    }

                    break;
                case '\r':
                case '\n':
                    isValid = false;
                    break;
            }
        }

        // An unmatched suffix yields to the next mention opener, or remains literal through end of text.
        return new AliasSuffix(false, FindNextMentionStart(text, aliasStart), null);
    }

    private static int FindNextMentionStart(string text, int start)
    {
        for (var index = start; index < text.Length; index++)
        {
            if (text[index] == '@' &&
                ((index + 1 < text.Length && text[index + 1] == '[') ||
                    (index + 2 < text.Length && text[index + 1] == '@' && text[index + 2] == '[')))
            {
                return index;
            }
        }

        return text.Length;
    }

    private readonly record struct ScannedToken(
        int Start,
        int Length,
        TokenKind Kind,
        CharacterMentionOccurrence? Occurrence = null);

    private readonly record struct AliasSuffix(bool IsValid, int End, string? Alias);
}
