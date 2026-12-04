using System.Collections.Immutable;
using FluentAssertions;
using Gamebook.Domain.Entries;
using Gamebook.Testing.Common.AutoData;

namespace Gamebook.Domain.Tests.Entries;

public partial class EntryTests
{
    public sealed class Constructor : EntryTests
    {
        [Fact]
        public void Should_PreserveUnicodeParagraphsAlphanumericCodeAndChoiceTarget()
        {
            var target = new EntryId(new ActId("1"), new ChapterId("2"), new SceneId("3"), new EntryCode("4A"));
            var entry = new Entry(
                target,
                [
                    new Paragraph("Árvíztűrő tükörfúrógép."),
                    new Paragraph("魔法の本を開く。")
                ],
                [new Choice("Folytatás", target)]);

            entry.Id.Code.Should().Be(new EntryCode("4A"));
            entry.Paragraphs[0].Text.Should().Be("Árvíztűrő tükörfúrógép.");
            entry.Paragraphs[1].Text.Should().Be("魔法の本を開く。");
            entry.Choices[0].Target.Should().Be(target);
        }

        [Theory]
        [GamebookAutoData]
        public void Should_RejectConstruction_When_TheParagraphArrayIsUninitialized(EntryId id)
        {
            FluentActions.Invoking(() => new Entry(id, default, ImmutableArray<Choice>.Empty)).Should().ThrowExactly<ArgumentException>();
        }

        [Fact]
        public void Should_RejectConstruction_When_TheIdentifierIsUninitialized()
        {
            FluentActions.Invoking(() => new Entry(default, ImmutableArray<Paragraph>.Empty, ImmutableArray<Choice>.Empty)).Should().ThrowExactly<ArgumentException>();
        }
    }
}
