using FluentAssertions;

namespace Gamebook.Domain.Tests;

public sealed class EntryCodeTests
{
    [Fact]
    public void Should_RejectNullCodeText()
    {
        FluentActions.Invoking(() => new EntryCode(null!)).Should().ThrowExactly<ArgumentNullException>();
    }
}
