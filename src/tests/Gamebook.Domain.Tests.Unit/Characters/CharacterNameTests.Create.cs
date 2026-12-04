using FluentAssertions;
using Gamebook.Domain.Characters;
using Gamebook.Domain.Errors;
using static Gamebook.Domain.Tests.Characters.CharacterTestData;

namespace Gamebook.Domain.Tests.Characters;

public partial class CharacterNameTests
{
    public sealed class Create : CharacterNameTests
    {
        [Fact]
        public void Should_TrimWhitespace_When_CreatingACharacterName()
        {
            Name("  Ann ").ToString().Should().Be("Ann");
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("A[b")]
        [InlineData("A]b")]
        [InlineData("A\nb")]
        [InlineData("A\rb")]
        public void Should_ReturnAnInvalidNameError_When_TextIsBlankOrContainsReservedCharacters(string? text)
        {
            CharacterName.Create(text).Match(_ => false, error => error is InvalidCharacterName).Should().BeTrue();
        }

        [Fact]
        public void Should_AcceptAtMostOneHundredCharacters()
        {
            CharacterName.Create(new string('a', 101)).Match(_ => false, _ => true).Should().BeTrue();
            CharacterName.Create(new string('a', 100)).Match(_ => true, _ => false).Should().BeTrue();
        }
    }
}
