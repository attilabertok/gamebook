using FluentAssertions;
using Gamebook.Domain.Characters;

namespace Gamebook.Domain.Tests.Characters;

public partial class CharacterMentionParserTests
{
    public sealed class RenderText : CharacterMentionParserTests
    {
        [Fact]
        public void Should_RenderAliasesWithoutOptIn()
        {
            CharacterMentionParser.RenderText("@[Mira](the captain)").Should().Be("the captain");
        }

        [Fact]
        public void Should_RenderTheAliasVerbatim()
        {
            const string spacedAlias = "@[Mira]( captain )";
            const string spaceAlias = "@[Mira]( )";

            CharacterMentionParser.RenderText(spacedAlias)
                .Should().Be(" captain ");

            CharacterMentionParser.Find(spaceAlias)
                .Select(mention => mention.Name).Should().Equal("Mira");
            CharacterMentionParser.RenderText(spaceAlias)
                .Should().Be(" ");
        }

        [Fact]
        public void Should_RenderAnEscapedAliasedMentionAsLiteralText()
        {
            const string text = "@@[Mira](captain)";

            CharacterMentionParser.Find(text).Should().BeEmpty();
            CharacterMentionParser.RenderText(text)
                .Should().Be("@[Mira](captain)");
        }

        [Theory]
        [InlineData("@[Mira]()")]
        [InlineData("@[Mira](open")]
        [InlineData("@[Mira](a(b))")]
        [InlineData("@[Mira](a\rb)")]
        [InlineData("@[Mira](a\nb)")]
        public void Should_PreserveMalformedAliasTextWithoutPartialReferences(string text)
        {
            CharacterMentionParser.Find(text).Should().BeEmpty();
            CharacterMentionParser.RenderText(text).Should().Be(text);
            var renamed = CharacterMentionParser.Rename(text, "Mira", "Ada");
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
            var mentions = CharacterMentionParser.Find(text);

            mentions.Select(mention => (mention.Name, mention.Start))
                .Should().Equal(("Ada", text.IndexOf("@[Ada]", StringComparison.Ordinal)));
            CharacterMentionParser.RenderText(text).Should().Be(expectedRender);

            var innerRename = CharacterMentionParser.Rename(text, "Ivo", "Ivan");
            innerRename.Text.Should().Be(text);
            innerRename.Count.Should().Be(0);

            var laterRename = CharacterMentionParser.Rename(text, "Ada", "Zara");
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
            var mentions = CharacterMentionParser.Find(text);

            mentions.Select(mention => (mention.Name, mention.Start))
                .Should().Equal(("Ivo", text.IndexOf("@[Ivo]", StringComparison.Ordinal)));
            CharacterMentionParser.RenderText(text).Should().Be(expectedRender);

            var renamed = CharacterMentionParser.Rename(text, "Ivo", "Ada");
            renamed.Text.Should().Be(expectedRename);
            renamed.Count.Should().Be(1);
        }
    }
}
