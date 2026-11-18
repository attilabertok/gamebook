using Gamebook.Desktop.Services;
using Gamebook.Domain.Foundation;
using Gamebook.UI.Operations;

namespace Gamebook.Desktop.ViewModels;

public sealed record ReaderFeedback(Option<ReaderActionKind> ActiveAction, Option<ReaderFailureNotice> Failure)
{
    public static ReaderFeedback Idle { get; } = new(Option<ReaderActionKind>.None(), Option<ReaderFailureNotice>.None());

    public bool IsWorking => ActiveAction.Match(_ => true, () => false);

    public bool HasFailure => Failure.Match(_ => true, () => false);

    public string WorkingMessage => ActiveAction.Match(ReaderFeedbackMessages.Working, () => string.Empty);

    public string FailureMessage => Failure.Match(notice => notice.Message, () => string.Empty);

    public static ReaderFeedback Begin(ReaderActionKind action) =>
        new(Option<ReaderActionKind>.Some(action), Option<ReaderFailureNotice>.None());

    public static ReaderFeedback Complete(ReaderNavigationFinished navigation) =>
        navigation.Outcome == UiOperationOutcome.Failed
            ? new ReaderFeedback(Option<ReaderActionKind>.None(), Option<ReaderFailureNotice>.Some(ReaderFailureNotice.From(navigation)))
            : Idle;
}
