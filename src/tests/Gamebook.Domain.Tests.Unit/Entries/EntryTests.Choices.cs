using System.Collections.Immutable;
using FluentAssertions;
using Gamebook.Domain.Entries;
using Gamebook.Testing.Common.AutoData;

namespace Gamebook.Domain.Tests.Entries;

public partial class EntryTests
{
    public sealed class Choices : EntryTests
    {
        [Theory]
        [GamebookAutoData]
        public void Should_RejectAnUninitializedChoiceArray_When_CopyingAnEntry(EntryId id)
        {
            var entry = new Entry(id, ImmutableArray<Paragraph>.Empty, ImmutableArray<Choice>.Empty);

            FluentActions.Invoking(() => entry with { Choices = default }).Should().ThrowExactly<ArgumentException>();
        }
    }
}
