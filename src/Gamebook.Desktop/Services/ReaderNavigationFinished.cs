using Gamebook.Domain;
using Gamebook.UI.Operations;

namespace Gamebook.Desktop.Services;

public sealed record ReaderNavigationFinished(ReaderActionKind Kind, UiOperationOutcome Outcome, ReadingFrame Before, ReadingFrame After);
