using FluentAssertions;
using Gamebook.Domain.Entries;

namespace Gamebook.Domain.Tests.Entries;

public partial class ChoiceTests
{
    public sealed class Constructor : ChoiceTests
    {
        [Fact]
        public void Should_RejectConstruction_When_TheTargetIsUninitialized()
        {
            FluentActions.Invoking(() => new Choice("Continue", default)).Should().ThrowExactly<ArgumentException>();
        }
    }
}
