namespace Gamebook.Editor.ViewModels;

public static class SaveFeedbackExtensions
{
    public static string Display(this SaveFeedback feedback, DraftState draftState) =>
        (Feedback: feedback, DraftState: draftState) switch
        {
            (SaveFeedback.Saving, _) => "Saving…",
            (_, DraftState.Unsaved) => "Unsaved changes",
            (SaveFeedback.Saved, DraftState.Clean) => "Saved",
            _ => "No unsaved changes",
        };
}
