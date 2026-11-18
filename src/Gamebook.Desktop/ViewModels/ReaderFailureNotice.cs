using Gamebook.Desktop.Services;

namespace Gamebook.Desktop.ViewModels;

public sealed record ReaderFailureNotice(ReaderActionKind Action, ReaderRecoveryKind Recovery)
{
    public string Message => ReaderFeedbackMessages.Failure(this);

    public static ReaderFailureNotice From(ReaderNavigationFinished navigation) =>
        new(navigation.Kind, ReaderRecoveryPolicy.Classify(navigation.Before, navigation.After));
}
