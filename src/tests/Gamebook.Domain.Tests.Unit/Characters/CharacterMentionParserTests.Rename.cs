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
    }
}
