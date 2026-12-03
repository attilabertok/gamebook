using FluentAssertions;
using static Gamebook.Domain.Tests.CharacterTestData;

namespace Gamebook.Domain.Tests;

public partial class CharacterNameTests
{
    public new sealed class Equals : CharacterNameTests
    {
        [Fact]
        public void Should_CompareAndHashNamesWithoutRegardToCase()
        {
            Name("Ann").Should().Be(Name("ANN"));
            Name("Ann").GetHashCode().Should().Be(Name("aNn").GetHashCode());
            Name("Ann").Should().NotBe(Name("Bob"));
        }
    }
}
