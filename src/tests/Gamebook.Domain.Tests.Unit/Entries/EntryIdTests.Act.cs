using FluentAssertions;
using Gamebook.Domain.Entries;

namespace Gamebook.Domain.Tests.Entries;

public partial class EntryIdTests
{
    public sealed class Act : EntryIdTests
    {
        [Fact]
        public void Should_RejectComponentAccess_When_TheEntryIdentifierIsUninitialized()
        {
            FluentActions.Invoking(() => _ = default(EntryId).Act).Should().ThrowExactly<InvalidOperationException>();
        }
    }
}
