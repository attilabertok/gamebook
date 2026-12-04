using FluentAssertions;
using Gamebook.Domain.Characters;
using Gamebook.Testing.Common.AutoData;

namespace Gamebook.Domain.Tests.Characters;

public partial class CharacterMentionParserTests
{
    public sealed class Find : CharacterMentionParserTests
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
    }
}
