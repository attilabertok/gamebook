using Gamebook.Desktop.Services;

namespace Gamebook.Desktop.ViewModels;

internal static class ReaderFeedbackMessages
{
    public static string Working(ReaderActionKind action) => action switch
    {
        ReaderActionKind.Start => "Starting reading…",
        ReaderActionKind.FollowChoice => "Opening passage…",
        ReaderActionKind.Back or ReaderActionKind.Forward => "Opening reading history…",
        ReaderActionKind.Restart => "Restarting story…",
        ReaderActionKind.OpenBook => "Opening book…",
        _ => string.Empty,
    };

    public static string Failure(ReaderFailureNotice notice) =>
        $"{FailureAction(notice.Action)} {Recovery(notice.Recovery)}";

    private static string FailureAction(ReaderActionKind action) => action switch
    {
        ReaderActionKind.Start => "Reading could not start.",
        ReaderActionKind.FollowChoice => "This choice could not be opened.",
        ReaderActionKind.Back or ReaderActionKind.Forward => "Reading history could not be opened.",
        ReaderActionKind.Restart => "The story could not restart.",
        ReaderActionKind.OpenBook => "The selected book could not be opened.",
        _ => "The action could not be completed.",
    };

    private static string Recovery(ReaderRecoveryKind recovery) => recovery switch
    {
        ReaderRecoveryKind.PathRetained => "Your reading path is unchanged. You can try another action or open another book.",
        ReaderRecoveryKind.NoStartedPath => "No reading path has been started.",
        ReaderRecoveryKind.StateChanged => "The reading state changed. Check the current passage before continuing.",
        _ => string.Empty,
    };
}
