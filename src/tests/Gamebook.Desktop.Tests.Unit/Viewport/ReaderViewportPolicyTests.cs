using Gamebook.Desktop.Navigation;
using Gamebook.Desktop.Viewport;
using Gamebook.Domain.Foundation;
using Gamebook.UI.Operations;

namespace Gamebook.Desktop.Tests.Unit.Viewport;

public partial class ReaderViewportPolicyTests
{
    private static ReaderViewportTransition Transition(ReaderActionKind action, UiOperationOutcome outcome) =>
        new(action, outcome, Option<ReaderViewportSnapshot>.None(), Option<int>.Some(0));
}
