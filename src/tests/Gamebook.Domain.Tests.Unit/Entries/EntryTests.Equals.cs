using FluentAssertions;
using Gamebook.Domain.Entries;

namespace Gamebook.Domain.Tests.Entries;

public partial class EntryTests
{
    public new sealed class Equals : EntryTests
    {
        [Fact]
        public void Should_CompareEqualAndHashEqually_When_IdentifiersParagraphsAndChoicesMatch()
        {
            var firstId = new EntryId(new ActId("1"), new ChapterId("2"), new SceneId("3"), new EntryCode("4A"));
            var secondId = new EntryId(new ActId("1"), new ChapterId("2"), new SceneId("3"), new EntryCode("4A"));

            var first = new Entry(
                firstId,
                [
                    new Paragraph("You wake in a library."),
                    new Paragraph("A lantern flickers nearby.")
                ],
                [
                    new Choice("Take the lantern", firstId),
                    new Choice("Keep walking", secondId)
                ]);
            var second = new Entry(
                secondId,
                [
                    new Paragraph("You wake in a library."),
                    new Paragraph("A lantern flickers nearby.")
                ],
                [
                    new Choice("Take the lantern", firstId),
                    new Choice("Keep walking", secondId)
                ]);

            second.Should().Be(first);
            second.GetHashCode().Should().Be(first.GetHashCode());
        }
    }
}
