using System.Collections.Immutable;
using FluentAssertions;
using Gamebook.Domain.Ids;

namespace Gamebook.Domain.Tests;

public sealed class EntryIdTests
{
    [Fact]
    public void TypedIds_WithSameValue_AreEqual()
    {
        new ActId("1").Should().Be(new ActId("1"));
        new ActId("2").Should().NotBe(new ActId("1"));

        new ChapterId("2").Should().Be(new ChapterId("2"));
        new ChapterId("3").Should().NotBe(new ChapterId("2"));

        new SceneId("3").Should().Be(new SceneId("3"));
        new SceneId("4").Should().NotBe(new SceneId("3"));

        new EntryCode("4A").Should().Be(new EntryCode("4A"));
        new EntryCode("4B").Should().NotBe(new EntryCode("4A"));
    }

    [Fact]
    public void DefaultTypedIds_RejectValueAccess()
    {
        FluentActions.Invoking(() => _ = default(ActId).Value).Should().ThrowExactly<InvalidOperationException>();
        FluentActions.Invoking(() => _ = default(ChapterId).Value).Should().ThrowExactly<InvalidOperationException>();
        FluentActions.Invoking(() => _ = default(SceneId).Value).Should().ThrowExactly<InvalidOperationException>();
        FluentActions.Invoking(() => _ = default(EntryCode).Value).Should().ThrowExactly<InvalidOperationException>();
    }

    [Fact]
    public void EntryId_WithSameComponents_IsEqual()
    {
        var first = new EntryId(new ActId("1"), new ChapterId("2"), new SceneId("3"), new EntryCode("4A"));
        var second = new EntryId(new ActId("1"), new ChapterId("2"), new SceneId("3"), new EntryCode("4A"));
        var different = new EntryId(new ActId("1"), new ChapterId("2"), new SceneId("3"), new EntryCode("4B"));

        second.Should().Be(first);
        different.Should().NotBe(first);
    }

    [Fact]
    public void EntryId_RejectsDefaultComponents()
    {
        FluentActions.Invoking(() => new EntryId(default, new ChapterId("2"), new SceneId("3"), new EntryCode("4A"))).Should().ThrowExactly<ArgumentException>();
        FluentActions.Invoking(() => new EntryId(new ActId("1"), default, new SceneId("3"), new EntryCode("4A"))).Should().ThrowExactly<ArgumentException>();
        FluentActions.Invoking(() => new EntryId(new ActId("1"), new ChapterId("2"), default, new EntryCode("4A"))).Should().ThrowExactly<ArgumentException>();
        FluentActions.Invoking(() => new EntryId(new ActId("1"), new ChapterId("2"), new SceneId("3"), default)).Should().ThrowExactly<ArgumentException>();
    }

    [Fact]
    public void DefaultEntryId_RejectsComponentAccess()
    {
        FluentActions.Invoking(() => _ = default(EntryId).Act).Should().ThrowExactly<InvalidOperationException>();
    }

    [Fact]
    public void Entry_PreservesUnicodeParagraphText_AndAlphaNumericEntryCode()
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
    public void Entry_WithEquivalentParagraphsAndChoices_IsEqual()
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

    [Fact]
    public void EntryCode_RejectsNullText()
    {
        FluentActions.Invoking(() => new EntryCode(null!)).Should().ThrowExactly<ArgumentNullException>();
    }

    [Fact]
    public void Paragraph_RejectsNullText()
    {
        FluentActions.Invoking(() => new Paragraph(null!)).Should().ThrowExactly<ArgumentNullException>();
    }

    [Fact]
    public void Paragraph_WithExpressionRejectsNullText()
    {
        FluentActions.Invoking(() => new Paragraph("Valid") with { Text = null! }).Should().ThrowExactly<ArgumentNullException>();
    }

    [Fact]
    public void Choice_RejectsDefaultTarget()
    {
        FluentActions.Invoking(() => new Choice("Continue", default)).Should().ThrowExactly<ArgumentException>();
    }

    [Fact]
    public void Entry_RejectsDefaultParagraphs()
    {
        var id = new EntryId(new ActId("1"), new ChapterId("2"), new SceneId("3"), new EntryCode("4A"));

        FluentActions.Invoking(() => new Entry(id, default, ImmutableArray<Choice>.Empty)).Should().ThrowExactly<ArgumentException>();
    }

    [Fact]
    public void Entry_RejectsDefaultId()
    {
        FluentActions.Invoking(() => new Entry(default, ImmutableArray<Paragraph>.Empty, ImmutableArray<Choice>.Empty)).Should().ThrowExactly<ArgumentException>();
    }

    [Fact]
    public void Entry_WithExpressionRejectsDefaultChoices()
    {
        var id = new EntryId(new ActId("1"), new ChapterId("2"), new SceneId("3"), new EntryCode("4A"));
        var entry = new Entry(id, ImmutableArray<Paragraph>.Empty, ImmutableArray<Choice>.Empty);

        FluentActions.Invoking(() => entry with { Choices = default }).Should().ThrowExactly<ArgumentException>();
    }
}
