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
        [.. Scan(text)
            .Where(token => token.Kind == TokenKind.Mention)
            .Select(token => token.Occurrence!)];

    public static string RenderText(string text)
    {
        var tokens = Scan(text);
        return RenderText(text, tokens, null);
    }

    public static (
        string Text,
        ImmutableArray<CharacterMentionOccurrence> Mentions,
        ImmutableArray<int> SourceToRenderedOffsets) RenderTextWithSourceOffsets(string text)
    {
        var tokens = Scan(text);
        var sourceToRenderedOffsets = new int[text.Length + 1];
        var rendered = RenderText(text, tokens, sourceToRenderedOffsets);
        var mentions = tokens
            .Where(token => token.Kind == TokenKind.Mention)
            .Select(token => token.Occurrence!)
            .ToImmutableArray();
        return (
            Text: rendered,
            Mentions: mentions,
            SourceToRenderedOffsets: ImmutableArray.CreateRange(sourceToRenderedOffsets));
    }

    public static (string Text, int Count) Rename(string text, string oldName, string newName)
    {
        var tokens = Scan(text);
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

    private static string RenderText(
        string text,
        ImmutableArray<ScannedToken> tokens,
        int[]? sourceToRenderedOffsets)
    {
        var rendered = new StringBuilder(text.Length);
        var renderedOffset = 0;
        foreach (var token in tokens)
        {
            if (sourceToRenderedOffsets is not null)
            {
                sourceToRenderedOffsets[token.Start] = renderedOffset;
            }

            switch (token.Kind)
            {
                case TokenKind.Literal:
                    rendered.Append(text, token.Start, token.Length);
                    if (sourceToRenderedOffsets is not null)
                    {
                        for (var index = 1; index <= token.Length; index++)
                        {
                            sourceToRenderedOffsets[token.Start + index] = renderedOffset + index;
                        }
                    }

                    renderedOffset += token.Length;
                    break;
                case TokenKind.Mention:
                    var displayText = token.Occurrence!.DisplayText;
                    rendered.Append(displayText);
                    if (sourceToRenderedOffsets is not null)
                    {
                        for (var index = 1; index < token.Length; index++)
                        {
                            sourceToRenderedOffsets[token.Start + index] = renderedOffset;
                        }

                        sourceToRenderedOffsets[token.Start + token.Length] = renderedOffset + displayText.Length;
                    }

                    renderedOffset += displayText.Length;
                    break;
                case TokenKind.Escaped:
                    rendered.Append(text, token.Start + 1, token.Length - 1);
                    if (sourceToRenderedOffsets is not null)
                    {
                        for (var index = 1; index <= token.Length; index++)
                        {
                            sourceToRenderedOffsets[token.Start + index] = renderedOffset + index - 1;
                        }
                    }

                    renderedOffset += token.Length - 1;
                    break;
            }
        }

        return rendered.ToString();
    }

    private static ImmutableArray<ScannedToken> Scan(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var candidates = new List<MentionCandidate>();
        var aliasCandidates = new List<MentionCandidate>();
        var mentionStarts = new List<int>();
        var parentheses = new Stack<ParenthesisFrame>();
        var lineBreakCount = 0;

        // Alias candidates are source-ordered, so this pointer binds each opener once.
        var aliasCandidateIndex = 0;

        for (var index = 0; index < text.Length; index++)
        {
            if (IsMentionStart(text, index))
            {
                mentionStarts.Add(index);
                if (TryReadCandidate(text, index, out var candidate))
                {
                    candidates.Add(candidate);
                    if (candidate.OpenParenthesis >= 0)
                    {
                        aliasCandidates.Add(candidate);
                    }
                }
            }

            if (text[index] == '(')
            {
                if (parentheses.TryPeek(out var parent))
                {
                    parent.HasNestedParenthesis = true;
                }

                var frame = new ParenthesisFrame(lineBreakCount);
                while (aliasCandidateIndex < aliasCandidates.Count &&
                    aliasCandidates[aliasCandidateIndex].OpenParenthesis < index)
                {
                    aliasCandidateIndex++;
                }

                while (aliasCandidateIndex < aliasCandidates.Count &&
                    aliasCandidates[aliasCandidateIndex].OpenParenthesis == index)
                {
                    aliasCandidates[aliasCandidateIndex].Parenthesis = frame;
                    aliasCandidateIndex++;
                }

                parentheses.Push(frame);
            }
            else if (text[index] == ')' && parentheses.TryPop(out var frame))
            {
                frame.CloseIndex = index;
                frame.HasLineBreak = lineBreakCount > frame.LineBreakCountAtOpen;
            }

            if (text[index] is '\r' or '\n')
            {
                lineBreakCount++;
            }
        }

        var tokens = ImmutableArray.CreateBuilder<ScannedToken>();
        var sourceIndex = 0;
        var mentionStartIndex = 0;
        foreach (var candidate in candidates)
        {
            if (candidate.Start < sourceIndex)
            {
                continue;
            }

            if (sourceIndex < candidate.Start)
            {
                tokens.Add(new ScannedToken(sourceIndex, candidate.Start - sourceIndex, TokenKind.Literal));
            }

            var length = candidate.BaseEnd - candidate.Start;
            var kind = candidate.IsEscaped ? TokenKind.Escaped : TokenKind.Mention;
            CharacterMentionOccurrence? occurrence = candidate.IsEscaped
                ? null
                : new CharacterMentionOccurrence(candidate.Name, candidate.Start, length);

            if (candidate.OpenParenthesis >= 0)
            {
                var aliasStart = candidate.OpenParenthesis + 1;
                var parenthesis = candidate.Parenthesis!;
                if (parenthesis.CloseIndex < 0)
                {
                    while (mentionStartIndex < mentionStarts.Count &&
                        mentionStarts[mentionStartIndex] < aliasStart)
                    {
                        mentionStartIndex++;
                    }

                    var boundary = mentionStartIndex < mentionStarts.Count
                        ? mentionStarts[mentionStartIndex]
                        : text.Length;
                    length = boundary - candidate.Start;
                    kind = candidate.IsEscaped ? TokenKind.Escaped : TokenKind.Literal;
                    occurrence = null;
                }
                else
                {
                    length = parenthesis.CloseIndex + 1 - candidate.Start;
                    var aliasIsValid =
                        parenthesis.CloseIndex > aliasStart &&
                        !parenthesis.HasNestedParenthesis &&
                        !parenthesis.HasLineBreak;
                    if (aliasIsValid)
                    {
                        kind = candidate.IsEscaped ? TokenKind.Escaped : TokenKind.Mention;
                        occurrence = candidate.IsEscaped
                            ? null
                            : new CharacterMentionOccurrence(
                                candidate.Name,
                                candidate.Start,
                                length,
                                text[aliasStart..parenthesis.CloseIndex]);
                    }
                    else
                    {
                        kind = candidate.IsEscaped ? TokenKind.Escaped : TokenKind.Literal;
                        occurrence = null;
                    }
                }
            }

            tokens.Add(new ScannedToken(candidate.Start, length, kind, occurrence));
            sourceIndex = candidate.Start + length;
        }

        if (sourceIndex < text.Length)
        {
            tokens.Add(new ScannedToken(sourceIndex, text.Length - sourceIndex, TokenKind.Literal));
        }

        return tokens.ToImmutable();
    }

    private static bool IsMentionStart(string text, int index) =>
        text[index] == '@' &&
        ((index + 1 < text.Length && text[index + 1] == '[') ||
            (index + 2 < text.Length && text[index + 1] == '@' && text[index + 2] == '['));

    private static bool TryReadCandidate(string text, int start, out MentionCandidate candidate)
    {
        candidate = null!;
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

        var openParenthesis = closeBracket + 1 < text.Length && text[closeBracket + 1] == '('
            ? closeBracket + 1
            : -1;
        candidate = new MentionCandidate(
            start,
            text[nameStart..closeBracket],
            closeBracket + 1,
            escaped,
            openParenthesis);
        return true;
    }

    private readonly record struct ScannedToken(
        int Start,
        int Length,
        TokenKind Kind,
        CharacterMentionOccurrence? Occurrence = null);

    private sealed class MentionCandidate(
        int start,
        string name,
        int baseEnd,
        bool isEscaped,
        int openParenthesis)
    {
        public int Start { get; } = start;

        public string Name { get; } = name;

        public int BaseEnd { get; } = baseEnd;

        public bool IsEscaped { get; } = isEscaped;

        public int OpenParenthesis { get; } = openParenthesis;

        public ParenthesisFrame? Parenthesis { get; set; }
    }

    private sealed class ParenthesisFrame(int lineBreakCountAtOpen)
    {
        public int CloseIndex { get; set; } = -1;

        public bool HasNestedParenthesis { get; set; }

        public bool HasLineBreak { get; set; }

        public int LineBreakCountAtOpen { get; } = lineBreakCountAtOpen;
    }
}
