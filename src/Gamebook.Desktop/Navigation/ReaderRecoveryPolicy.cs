using Gamebook.Domain.Reading;

namespace Gamebook.Desktop.Navigation;

internal static class ReaderRecoveryPolicy
{
    public static ReaderRecoveryKind Classify(ReadingFrame before, ReadingFrame after)
    {
        if (before.Trail.IsEmpty)
        {
            return after.Trail.IsEmpty ? ReaderRecoveryKind.NoStartedPath : ReaderRecoveryKind.StateChanged;
        }

        return before.Equals(after) ? ReaderRecoveryKind.PathRetained : ReaderRecoveryKind.StateChanged;
    }
}
