using FluentAssertions;
using Gamebook.Domain.Foundation;

namespace Gamebook.Domain.Tests.Foundation;

public partial class UnitTests
{
    public new sealed class Equals : UnitTests
    {
        [Fact]
        public void Should_CompareEqualAndHashEquallyAcrossUnitValues()
        {
            var first = Unit.Value;
            var second = Unit.Value;

            second.Should().Be(first);
            (first == second).Should().BeTrue();
            (first != second).Should().BeFalse();
            second.GetHashCode().Should().Be(first.GetHashCode());
        }

        [Fact]
        public void Should_CompareEqualOnlyToBoxedUnitValues()
        {
            var unit = Unit.Value;
            object otherUnit = Unit.Value;
            object nonUnit = new object();

            unit.Equals(otherUnit).Should().BeTrue();
            unit.Equals(nonUnit).Should().BeFalse();
            unit.Equals(null).Should().BeFalse();
        }
    }
}
