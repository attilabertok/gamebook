using FluentAssertions;

namespace Gamebook.Domain.Tests;

public sealed class ChoiceTests
{
    [Fact]
    public void Should_RejectConstruction_When_TheTargetIsUninitialized()
    {
        FluentActions.Invoking(() => new Choice("Continue", default)).Should().ThrowExactly<ArgumentException>();
    }
}
