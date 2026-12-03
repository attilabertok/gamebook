using Gamebook.Desktop.Navigation;
using Gamebook.Domain.Foundation;
using Gamebook.UI.Operations;

namespace Gamebook.Desktop.Viewport;

public sealed record ReaderViewportTransition(
    ReaderActionKind Kind,
    UiOperationOutcome Outcome,
    Option<ReaderViewportSnapshot> Saved,
    Option<int> CurrentPassageStartIndex);
