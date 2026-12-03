using Gamebook.Domain.Reading;

namespace Gamebook.Desktop.Navigation;

public sealed record ReaderNavigationStarted(ReaderActionKind Kind, ReadingFrame Before);
