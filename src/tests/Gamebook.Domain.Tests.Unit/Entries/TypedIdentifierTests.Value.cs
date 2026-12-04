using FluentAssertions;
using Gamebook.Domain.Entries;

namespace Gamebook.Domain.Tests.Entries;

public partial class TypedIdentifierTests
{
    public sealed class Value : TypedIdentifierTests
    {
        [Fact]
        public void Should_RejectValueAccess_When_ATypedIdentifierIsUninitialized()
        {
            FluentActions.Invoking(() => _ = default(ActId).Value).Should().ThrowExactly<InvalidOperationException>();
            FluentActions.Invoking(() => _ = default(ChapterId).Value).Should().ThrowExactly<InvalidOperationException>();
            FluentActions.Invoking(() => _ = default(SceneId).Value).Should().ThrowExactly<InvalidOperationException>();
            FluentActions.Invoking(() => _ = default(EntryCode).Value).Should().ThrowExactly<InvalidOperationException>();
        }
    }
}
