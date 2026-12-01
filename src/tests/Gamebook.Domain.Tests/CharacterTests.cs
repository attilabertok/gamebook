using FluentAssertions;
using Gamebook.Domain.Errors;

namespace Gamebook.Domain.Tests;

public sealed class CharacterTests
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

    [Fact]
    public void Should_CompareAndHashNamesWithoutRegardToCase()
    {
        Name("Ann").Should().Be(Name("ANN"));
        Name("Ann").GetHashCode().Should().Be(Name("aNn").GetHashCode());
        Name("Ann").Should().NotBe(Name("Bob"));
    }

    [Fact]
    public void Should_CompareCharactersByNameAndColor()
    {
        new Character(Name("Ann"), NameColor.Default).Should().Be(new Character(Name("ann"), NameColor.Default));
        new Character(Name("Ann"), NameColor.Default).Should().NotBe(new Character(Name("Ann"), NameColor.FromRgb(1, 2, 3)));
    }

    private static CharacterName Name(string text) =>
        CharacterName.Create(text).Match(name => name, error => throw new InvalidOperationException(error.ToString()));
}
