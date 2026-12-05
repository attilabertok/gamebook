using FluentAssertions;
using Gamebook.Domain.Characters;

namespace Gamebook.Domain.Tests.Characters;

public partial class CharacterMentionParserTests
{
    public sealed class RenderText : CharacterMentionParserTests
    {
        [Fact]
        public void Should_RenderTheAliasVerbatim_When_AliasesAreEnabled()
        {
            const string spacedAlias = "@[Mira]( captain )";
            const string spaceAlias = "@[Mira]( )";

            CharacterMentionParser.RenderText(spacedAlias, MentionSyntax.Aliases)
                .Should().Be(" captain ");

            CharacterMentionParser.Find(spaceAlias, MentionSyntax.Aliases)
                .Select(mention => mention.Name).Should().Equal("Mira");
            CharacterMentionParser.RenderText(spaceAlias, MentionSyntax.Aliases)
                .Should().Be(" ");
        }

        [Fact]
        public void Should_RenderAnEscapedAliasedMentionAsLiteralText_When_AliasesAreEnabled()
        {
            const string text = "@@[Mira](captain)";

            CharacterMentionParser.Find(text, MentionSyntax.Aliases).Should().BeEmpty();
            CharacterMentionParser.RenderText(text, MentionSyntax.Aliases)
                .Should().Be("@[Mira](captain)");
        }

        [Theory]
        [InlineData("@[Mira]()")]
        [InlineData("@[Mira](open")]
        [InlineData("@[Mira](a(b))")]
        [InlineData("@[Mira](a\rb)")]
        [InlineData("@[Mira](a\nb)")]
        public void Should_PreserveMalformedAliasTextWithoutPartialReferences_When_AliasesAreEnabled(string text)
        {
            CharacterMentionParser.Find(text, MentionSyntax.Aliases).Should().BeEmpty();
            CharacterMentionParser.RenderText(text, MentionSyntax.Aliases).Should().Be(text);
            var renamed = CharacterMentionParser.Rename(text, "Mira", "Ada", MentionSyntax.Aliases);
            renamed.Text.Should().Be(text);
            renamed.Count.Should().Be(0);
        }

        [Fact]
        public void Should_KeepLegacyEmptySuffixBehavior_When_AliasesAreDisabled()
        {
            const string text = "@[Mira]()";

            CharacterMentionParser.Find(text, MentionSyntax.Legacy)
                .Select(mention => mention.Name).Should().Equal("Mira");
            CharacterMentionParser.RenderText(text, MentionSyntax.Legacy).Should().Be("Mira()");
        }
    }
}
