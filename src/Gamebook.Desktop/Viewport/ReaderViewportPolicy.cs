using Gamebook.Desktop.Navigation;
using Gamebook.UI.Operations;

namespace Gamebook.Desktop.Viewport;

public static class ReaderViewportPolicy
{
    public static ReaderViewportDecision Decide(ReaderViewportTransition transition) =>
        new(ChooseIntent(transition), transition.Saved, transition.CurrentPassageStartIndex);

    private static ReaderViewportIntent ChooseIntent(ReaderViewportTransition transition)
    {
        if (ShouldKeepPosition(transition))
        {
            return ReaderViewportIntent.Keep;
        }

        return HasSavedHistoryPosition(transition)
            ? ReaderViewportIntent.RestoreOffset
            : ReaderViewportIntent.RevealCurrentPassage;
    }

    private static bool ShouldKeepPosition(ReaderViewportTransition transition) =>
        transition.Outcome != UiOperationOutcome.Completed || transition.Kind == ReaderActionKind.OpenBook;

    private static bool HasSavedHistoryPosition(ReaderViewportTransition transition) =>
        transition.Kind is ReaderActionKind.Back or ReaderActionKind.Forward
        && transition.Saved.Match(_ => true, () => false);
}
