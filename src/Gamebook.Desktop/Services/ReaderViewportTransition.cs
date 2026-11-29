using Gamebook.Domain.Foundation;
using Gamebook.UI.Operations;

namespace Gamebook.Desktop.Services;

public sealed record ReaderViewportTransition(
    ReaderActionKind Kind,
    UiOperationOutcome Outcome,
    Option<ReaderViewportSnapshot> Saved,
    Option<int> CurrentPassageStartIndex);
