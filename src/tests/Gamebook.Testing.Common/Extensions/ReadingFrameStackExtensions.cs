using System.Collections.Immutable;
using Gamebook.Domain;
using Gamebook.Testing.Common.CustomAssertions;

namespace Gamebook.Testing.Common;

public static class ReadingFrameStackExtensions
{
    public static ReadingFrameStackAssertions Should(this ImmutableStack<ReadingFrame> instance) =>
        new(instance);
}
