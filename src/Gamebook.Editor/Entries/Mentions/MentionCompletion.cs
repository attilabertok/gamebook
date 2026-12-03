using Gamebook.Domain.Characters;
using Gamebook.Domain.Foundation;

namespace Gamebook.Editor.Entries.Mentions;

public static class MentionCompletion
{
    public static Option<MentionCompletionSpan> Find(MentionEditorSnapshot snapshot) =>
        CanSuggest(snapshot) ? Find(snapshot.Text, snapshot.CaretIndex) : Option<MentionCompletionSpan>.None();

    public static Option<MentionCompletionSpan> Find(string text, int caret)
    {
        if (caret <= 0 || caret > text.Length)
        {
            return Option<MentionCompletionSpan>.None();
        }

        var start = text.LastIndexOf('@', caret - 1);
        if (!IsMentionStart(text, start))
        {
            return Option<MentionCompletionSpan>.None();
        }

        var query = text[(start + 1)..caret];
        return IsValidQuery(query)
            ? Option<MentionCompletionSpan>.Some(new(start, caret - start, query))
            : Option<MentionCompletionSpan>.None();
    }

    public static MentionInsertion Insert(string text, MentionCompletionSpan span, string name)
    {
        var token = $"@[{name}]";
        return new(text[..span.Start] + token + text[(span.Start + span.Length)..], span.Start + token.Length);
    }

    public static bool IsCurrent(MentionEditorSnapshot snapshot, MentionCompletionSpan expected) =>
        Find(snapshot).Match(current => current == expected, () => false);

    public static Option<MentionInsertion> TryInsert(MentionEditorSnapshot snapshot, MentionCompletionSpan expected, string name) =>
        Find(snapshot).Bind(current => current == expected
            ? Option<MentionInsertion>.Some(Insert(snapshot.Text, current, name))
            : Option<MentionInsertion>.None());

    private static bool CanSuggest(MentionEditorSnapshot snapshot) =>
        snapshot.Composition == TextCompositionState.Committed && snapshot.SelectionStart == snapshot.SelectionEnd;

    private static bool IsMentionStart(string text, int start) =>
        start >= 0 && (start == 0 || char.IsWhiteSpace(text[start - 1]) || text[start - 1] is '(' or '“' or '"');

    private static bool IsValidQuery(string query) => query.Length <= CharacterName.MaxLength && query.IndexOfAny(['[', ']', '\r', '\n', '@']) < 0;
}
