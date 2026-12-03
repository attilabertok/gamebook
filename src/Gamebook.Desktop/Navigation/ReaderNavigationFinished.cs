using Gamebook.Domain.Reading;
using Gamebook.UI.Operations;

namespace Gamebook.Desktop.Navigation;

public sealed record ReaderNavigationFinished(ReaderActionKind Kind, UiOperationOutcome Outcome, ReadingFrame Before, ReadingFrame After);
