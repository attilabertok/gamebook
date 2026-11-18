namespace Gamebook.Editor.Views;

public sealed record DraftDecisionRequest(string Title, string Message, string SaveText, string DiscardText, SaveVisibility SaveVisibility = SaveVisibility.Show);
