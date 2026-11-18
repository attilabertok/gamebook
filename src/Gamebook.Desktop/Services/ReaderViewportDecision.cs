using Gamebook.Domain.Foundation;

namespace Gamebook.Desktop.Services;

public sealed record ReaderViewportDecision(
    ReaderViewportIntent Intent,
    Option<ReaderViewportSnapshot> Saved,
    Option<int> CurrentPassageStartIndex);
