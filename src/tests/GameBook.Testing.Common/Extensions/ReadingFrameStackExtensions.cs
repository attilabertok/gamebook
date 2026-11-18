using System.Collections.Immutable;
using Gamebook.Domain;
using GameBook.Testing.Common.CustomAssertions;

namespace GameBook.Testing.Common;

public static class ReadingFrameStackExtensions
{
    public static ReadingFrameStackAssertions Should(this ImmutableStack<ReadingFrame> instance) =>
        new(instance);
}
