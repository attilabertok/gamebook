using FluentAssertions;
using Gamebook.Domain.Characters;
using Gamebook.Testing.Common.AutoData;

namespace Gamebook.Domain.Tests.Characters;

public partial class CharacterMentionParserTests
{
    public sealed class Rename : CharacterMentionParserTests
    {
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

        [Fact]
        public void Should_RenameTheReferenceAndPreserveItsAlias_When_AliasesAreEnabled()
        {
            var renamed = CharacterMentionParser.Rename(
                "@[Mira]( captain )",
                "mira",
                "Ada",
                MentionSyntax.Aliases);

            renamed.Text.Should().Be("@[Ada]( captain )");
            renamed.Count.Should().Be(1);
        }

        [Fact]
        public void Should_NotRenameEscapedOrUnrelatedAliasedMentions_When_AliasesAreEnabled()
        {
            const string text = "@@[Mira](captain) @[Ivo](scout)";

            var renamed = CharacterMentionParser.Rename(text, "Mira", "Ada", MentionSyntax.Aliases);

            renamed.Text.Should().Be(text);
            renamed.Count.Should().Be(0);
        }

        [Fact]
        public void Should_ApplyTheSelectedMentionSyntaxAndKeepSpeakerRenames()
        {
            var rename = new CharacterReferenceRename(
                CharacterName.Create("Mira").Match(name => name, error => throw new InvalidOperationException(error.ToString())),
                CharacterName.Create("Ada").Match(name => name, error => throw new InvalidOperationException(error.ToString())));

            var renamed = rename.Apply("[Mira]: @[Mira]( captain )", MentionSyntax.Aliases);

            renamed.Text.Should().Be("[Ada]: @[Ada]( captain )");
            renamed.Count.Should().Be(2);
        }

        [Fact]
        public void Should_ParseSpeakerAndMentionRenamesFromTheOriginalSource()
        {
            const string original = "@[Bob](open\n[Ann]: @[Ann](nested))";
            var rename = new CharacterReferenceRename(
                CharacterName.Create("Ann").Match(name => name, error => throw new InvalidOperationException(error.ToString())),
                CharacterName.Create("A)").Match(name => name, error => throw new InvalidOperationException(error.ToString())),
                MentionSyntax.Aliases);

            var renamed = rename.Apply(original);

            renamed.Text.Should().Be("@[Bob](open\n[A)]: @[Ann](nested))");
            renamed.Count.Should().Be(1);
        }
    }
}
