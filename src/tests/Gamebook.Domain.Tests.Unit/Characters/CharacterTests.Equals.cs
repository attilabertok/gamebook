using FluentAssertions;
using Gamebook.Domain.Characters;
using static Gamebook.Domain.Tests.Characters.CharacterTestData;

namespace Gamebook.Domain.Tests.Characters;

public partial class CharacterTests
{
    public new sealed class Equals : CharacterTests
    {
        [Fact]
        public void Should_CompareCharactersByNameAndColor()
        {
            new Character(Name("Ann"), NameColor.Default).Should().Be(new Character(Name("ann"), NameColor.Default));
            new Character(Name("Ann"), NameColor.Default).Should().NotBe(new Character(Name("Ann"), NameColor.FromRgb(1, 2, 3)));
        }
    }
}
