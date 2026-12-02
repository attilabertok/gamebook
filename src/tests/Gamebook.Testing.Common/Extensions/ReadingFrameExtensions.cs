using Gamebook.Domain;
using Gamebook.Testing.Common.CustomAssertions;

namespace Gamebook.Testing.Common;

public static class ReadingFrameExtensions
{
    public static ReadingFrameAssertions Should(this ReadingFrame instance) =>
        new(instance);
}
