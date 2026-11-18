using Gamebook.Domain;

namespace Gamebook.Desktop.Services;

public sealed record ReaderNavigationStarted(ReaderActionKind Kind, ReadingFrame Before);
