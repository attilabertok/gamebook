using Gamebook.Domain;
using GameBook.Testing.Common.CustomAssertions;

namespace GameBook.Testing.Common;

public static class ReadingFrameExtensions
{
    public static ReadingFrameAssertions Should(this ReadingFrame instance) =>
        new(instance);
}
