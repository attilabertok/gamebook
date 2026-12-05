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

        [Theory]
        [InlineData("@[Mira](a(@[Ivo])) @[Ada]", "@[Mira](a(@[Ivo])) Ada")]
        [InlineData("@[Mira](a\n@[Ivo]) @[Ada]", "@[Mira](a\n@[Ivo]) Ada")]
        [InlineData("@[Mira](a\r\n@[Ivo]) @[Ada]", "@[Mira](a\r\n@[Ivo]) Ada")]
        [InlineData("@@[Mira](a(@[Ivo])) @[Ada]", "@[Mira](a(@[Ivo])) Ada")]
        public void Should_KeepACompleteMalformedCandidateLiteral_When_AnotherMentionAppearsInsideIt(
            string text,
            string expectedRender)
        {
            var mentions = CharacterMentionParser.Find(text, MentionSyntax.Aliases);

            mentions.Select(mention => (mention.Name, mention.Start))
                .Should().Equal(("Ada", text.IndexOf("@[Ada]", StringComparison.Ordinal)));
            CharacterMentionParser.RenderText(text, MentionSyntax.Aliases).Should().Be(expectedRender);

            var innerRename = CharacterMentionParser.Rename(text, "Ivo", "Ivan", MentionSyntax.Aliases);
            innerRename.Text.Should().Be(text);
            innerRename.Count.Should().Be(0);

            var laterRename = CharacterMentionParser.Rename(text, "Ada", "Zara", MentionSyntax.Aliases);
            laterRename.Text.Should().Be(text.Replace("@[Ada]", "@[Zara]", StringComparison.Ordinal));
            laterRename.Count.Should().Be(1);
        }

        [Theory]
        [InlineData("@[Mira](open @[Ivo]", "@[Mira](open Ivo", "@[Mira](open @[Ada]")]
        [InlineData("@@[Mira](open @[Ivo]", "@[Mira](open Ivo", "@@[Mira](open @[Ada]")]
        public void Should_ResumeAtTheNextMention_When_AnAliasHasNoClosingParenthesis(
            string text,
            string expectedRender,
            string expectedRename)
        {
            var mentions = CharacterMentionParser.Find(text, MentionSyntax.Aliases);

            mentions.Select(mention => (mention.Name, mention.Start))
                .Should().Equal(("Ivo", text.IndexOf("@[Ivo]", StringComparison.Ordinal)));
            CharacterMentionParser.RenderText(text, MentionSyntax.Aliases).Should().Be(expectedRender);

            var renamed = CharacterMentionParser.Rename(text, "Ivo", "Ada", MentionSyntax.Aliases);
            renamed.Text.Should().Be(expectedRename);
            renamed.Count.Should().Be(1);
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
