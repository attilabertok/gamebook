using System.Collections.Immutable;
using FluentAssertions;
using Gamebook.Domain.Ids;
using Gamebook.Testing.Common.AutoData;

namespace Gamebook.Domain.Tests;

public sealed class EntryTests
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

    [Theory]
    [GamebookAutoData]
    public void Should_RejectAnUninitializedChoiceArray_When_CopyingAnEntry(EntryId id)
    {
        var entry = new Entry(id, ImmutableArray<Paragraph>.Empty, ImmutableArray<Choice>.Empty);

        FluentActions.Invoking(() => entry with { Choices = default }).Should().ThrowExactly<ArgumentException>();
    }
}
