namespace Gamebook.Editor.Drafts;

public sealed record DraftDecisionRequest(string Title, string Message, string SaveText, string DiscardText, SaveVisibility SaveVisibility = SaveVisibility.Show);
