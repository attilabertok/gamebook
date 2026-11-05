using FluentAssertions;
using Gamebook.Domain.Errors;
using Gamebook.Domain.Foundation;

namespace Gamebook.Domain.Tests;

public sealed class CharacterTests
{
    [Fact]
    public void Create_TrimsName()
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
    public void Create_RejectsInvalidNames(string? text)
    {
        CharacterName.Create(text).Match(_ => false, error => error is InvalidCharacterName).Should().BeTrue();
    }

    [Fact]
    public void Create_RejectsNamesLongerThan100Characters()
    {
        CharacterName.Create(new string('a', 101)).Match(_ => false, _ => true).Should().BeTrue();
        CharacterName.Create(new string('a', 100)).Match(_ => true, _ => false).Should().BeTrue();
    }

    [Fact]
    public void Equality_IsCaseInsensitive()
    {
        Name("Ann").Should().Be(Name("ANN"));
        Name("Ann").GetHashCode().Should().Be(Name("aNn").GetHashCode());
        Name("Ann").Should().NotBe(Name("Bob"));
    }

    [Fact]
    public void Character_HasValueEquality()
    {
        new Character(Name("Ann"), NameColor.Default).Should().Be(new Character(Name("ann"), NameColor.Default));
        new Character(Name("Ann"), NameColor.Default).Should().NotBe(new Character(Name("Ann"), NameColor.FromRgb(1, 2, 3)));
    }

    private static CharacterName Name(string text) =>
        CharacterName.Create(text).Match(name => name, error => throw new InvalidOperationException(error.ToString()));
}
