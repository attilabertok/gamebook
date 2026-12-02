using FluentAssertions;
using Gamebook.Domain;
using Gamebook.Testing.Common.AutoData;

namespace Gamebook.Domain.Tests;

public sealed class CharacterMentionParserTests
{
    [Theory]
    [GamebookInlineAutoData("Mara Vale", "Ivo Reed")]
    public void Should_FindAndRenderMultiwordNames_When_TextAlsoContainsEscapesAndAnEmail(
        string firstName,
        string secondName,
        string prefix)
    {
        var text = $"{prefix} @[{firstName}] @[{secondName}] @@[{firstName}] mara@example.org";

        CharacterMentionParser.Find(text).Select(mention => mention.Name).Should().Equal(firstName, secondName);
        CharacterMentionParser.RenderText(text).Should().Be($"{prefix} {firstName} {secondName} @[{firstName}] mara@example.org");
    }

    [Theory]
    [GamebookAutoData]
    public void Should_RenameOnlyCompleteUnescapedReferences_When_TheNameDiffersInCase(CharacterName replacement)
    {
        const string original = "@[MARA VALE] Mara Vale @@[Mara Vale] @[";
        var text = original;

        var renamed = CharacterMentionParser.Rename(text, "Mara Vale", replacement.Value);

        renamed.Text.Should().Be($"@[{replacement.Value}] Mara Vale @@[Mara Vale] @[");
        renamed.Count.Should().Be(1);
        text.Should().Be(original);
    }
}
