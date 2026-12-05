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

        [Fact]
        public void Should_FindAliasesWithOriginalSourceSpans_When_AliasesAreEnabled()
        {
            const string text = "P @[Atalides](Captain) Q @[Mira]";

            var mentions = CharacterMentionParser.Find(text, MentionSyntax.Aliases);

            mentions.Select(mention => (mention.Start, mention.Length)).Should()
                .Equal((2, 20), (25, 7));
            mentions.Select(mention => mention.Name).Should().Equal("Atalides", "Mira");
            mentions.Select(mention => mention.Alias).Should().Equal("Captain", null);
            mentions.Select(mention => mention.DisplayText).Should().Equal("Captain", "Mira");
        }

        [Fact]
        public void Should_DistinguishAnAbsentAliasFromAnAliasEqualToTheName()
        {
            var mentions = CharacterMentionParser.Find("@[Mira] @[Mira](Mira)", MentionSyntax.Aliases);

            mentions[0].Alias.Should().BeNull();
            mentions[0].DisplayText.Should().Be("Mira");
            mentions[1].Alias.Should().Be("Mira");
            mentions[1].DisplayText.Should().Be("Mira");
        }

        [Fact]
        public void Should_FindOnlyTheLaterMention_When_AnAliasContainsLineBreaks()
        {
            const string text = "@[Name](a\r\nb) X @[Mira]";

            var mentions = CharacterMentionParser.Find(text, MentionSyntax.Aliases);

            mentions.Select(mention => (mention.Name, mention.Start)).Should().Equal(("Mira", 16));
        }

        [Fact]
        public void Should_TreatAliasMentionTextAsLiteral_When_ItAppearsInsideAnAlias()
        {
            const string text = "@[Mira](ask @[Ivo])";

            var mentions = CharacterMentionParser.Find(text, MentionSyntax.Aliases);

            mentions.Select(mention => mention.Name).Should().Equal("Mira");
            mentions[0].DisplayText.Should().Be("ask @[Ivo]");
            var renamed = CharacterMentionParser.Rename(text, "Ivo", "Ada", MentionSyntax.Aliases);
            renamed.Text.Should().Be(text);
            renamed.Count.Should().Be(0);
        }

        [Fact]
        public void Should_KeepScanningAtTheSourceOffsetOfALaterMention_When_AnAliasIsMalformed()
        {
            const string text = "@[Mira](a(b)) @[Ivo]";

            var mentions = CharacterMentionParser.Find(text, MentionSyntax.Aliases);

            mentions.Select(mention => (mention.Name, mention.Start))
                .Should().Equal(("Ivo", text.IndexOf("@[Ivo]", StringComparison.Ordinal)));
        }

        [Fact]
        public void Should_FindTheLaterMentionAfterManyUnmatchedAliases()
        {
            const int candidateCount = 8_000;
            const string candidate = "@[x](";
            var text = string.Concat(Enumerable.Repeat(candidate, candidateCount)) + "@[Ada]";

            var mentions = CharacterMentionParser.Find(text, MentionSyntax.Aliases);

            mentions.Select(mention => (mention.Name, mention.Start))
                .Should().Equal(("Ada", candidate.Length * candidateCount));
        }

        [Fact]
        public void Should_KeepTheOriginalThreeValueOccurrenceDeconstruction()
        {
            var occurrence = new CharacterMentionOccurrence("Mira", 2, 7);
            var (name, start, length) = occurrence;

            name.Should().Be("Mira");
            start.Should().Be(2);
            length.Should().Be(7);
            occurrence.Alias.Should().BeNull();
            occurrence.DisplayText.Should().Be("Mira");
        }
    }
}
