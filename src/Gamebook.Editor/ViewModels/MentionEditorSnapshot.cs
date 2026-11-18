namespace Gamebook.Editor.ViewModels;

public sealed record MentionEditorSnapshot(string Text, int CaretIndex, int SelectionStart, int SelectionEnd, TextCompositionState Composition);
