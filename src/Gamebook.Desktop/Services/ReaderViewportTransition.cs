using Gamebook.Domain;
using Gamebook.Domain.Foundation;
using Gamebook.UI.Operations;

namespace Gamebook.Desktop.Services;

public sealed record ReaderViewportTransition(
    ReaderActionKind Kind,
    UiOperationOutcome Outcome,
    ReadingFrame Before,
    ReadingFrame After,
    Option<ReaderViewportSnapshot> Saved,
    Option<int> CurrentPassageStartIndex);
