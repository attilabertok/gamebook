using Gamebook.Domain.Foundation;

namespace Gamebook.Desktop.Viewport;

public sealed record ReaderViewportDecision(
    ReaderViewportIntent Intent,
    Option<ReaderViewportSnapshot> Saved,
    Option<int> CurrentPassageStartIndex);
