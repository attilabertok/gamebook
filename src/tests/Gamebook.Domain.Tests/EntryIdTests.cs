using System.Collections.Immutable;

namespace Gamebook.Domain.Tests;

public sealed class EntryIdTests
{
    [Fact]
    public void TypedIds_WithSameValue_AreEqual()
    {
        Assert.Equal(new ActId("1"), new ActId("1"));
        Assert.NotEqual(new ActId("1"), new ActId("2"));

        Assert.Equal(new ChapterId("2"), new ChapterId("2"));
        Assert.NotEqual(new ChapterId("2"), new ChapterId("3"));

        Assert.Equal(new SceneId("3"), new SceneId("3"));
        Assert.NotEqual(new SceneId("3"), new SceneId("4"));

        Assert.Equal(new EntryCode("4A"), new EntryCode("4A"));
        Assert.NotEqual(new EntryCode("4A"), new EntryCode("4B"));
    }

    [Fact]
    public void DefaultTypedIds_RejectValueAccess()
    {
        Assert.Throws<InvalidOperationException>(() => _ = default(ActId).Value);
        Assert.Throws<InvalidOperationException>(() => _ = default(ChapterId).Value);
        Assert.Throws<InvalidOperationException>(() => _ = default(SceneId).Value);
        Assert.Throws<InvalidOperationException>(() => _ = default(EntryCode).Value);
    }

    [Fact]
    public void EntryId_WithSameComponents_IsEqual()
    {
        var first = new EntryId(new ActId("1"), new ChapterId("2"), new SceneId("3"), new EntryCode("4A"));
        var second = new EntryId(new ActId("1"), new ChapterId("2"), new SceneId("3"), new EntryCode("4A"));
        var different = new EntryId(new ActId("1"), new ChapterId("2"), new SceneId("3"), new EntryCode("4B"));

        Assert.Equal(first, second);
        Assert.NotEqual(first, different);
    }

    [Fact]
    public void EntryId_RejectsDefaultComponents()
    {
        Assert.Throws<ArgumentException>(() => new EntryId(default, new ChapterId("2"), new SceneId("3"), new EntryCode("4A")));
        Assert.Throws<ArgumentException>(() => new EntryId(new ActId("1"), default, new SceneId("3"), new EntryCode("4A")));
        Assert.Throws<ArgumentException>(() => new EntryId(new ActId("1"), new ChapterId("2"), default, new EntryCode("4A")));
        Assert.Throws<ArgumentException>(() => new EntryId(new ActId("1"), new ChapterId("2"), new SceneId("3"), default));
    }

    [Fact]
    public void DefaultEntryId_RejectsComponentAccess()
    {
        Assert.Throws<InvalidOperationException>(() => _ = default(EntryId).Act);
    }

    [Fact]
    public void Entry_PreservesUnicodeParagraphText_AndAlphaNumericEntryCode()
    {
        var target = new EntryId(new ActId("1"), new ChapterId("2"), new SceneId("3"), new EntryCode("4A"));
        var entry = new Entry(
            target,
            ImmutableArray.Create(
                new Paragraph("Árvíztűrő tükörfúrógép."),
                new Paragraph("魔法の本を開く。")),
            ImmutableArray.Create(new Choice("Folytatás", target)));

        Assert.Equal(new EntryCode("4A"), entry.Id.Code);
        Assert.Equal("Árvíztűrő tükörfúrógép.", entry.Paragraphs[0].Text);
        Assert.Equal("魔法の本を開く。", entry.Paragraphs[1].Text);
        Assert.Equal(target, entry.Choices[0].Target);
    }

    [Fact]
    public void Entry_WithEquivalentParagraphsAndChoices_IsEqual()
    {
        var firstId = new EntryId(new ActId("1"), new ChapterId("2"), new SceneId("3"), new EntryCode("4A"));
        var secondId = new EntryId(new ActId("1"), new ChapterId("2"), new SceneId("3"), new EntryCode("4A"));

        var first = new Entry(
            firstId,
            ImmutableArray.Create(
                new Paragraph("You wake in a library."),
                new Paragraph("A lantern flickers nearby.")),
            ImmutableArray.Create(
                new Choice("Take the lantern", firstId),
                new Choice("Keep walking", secondId)));
        var second = new Entry(
            secondId,
            ImmutableArray.Create(
                new Paragraph("You wake in a library."),
                new Paragraph("A lantern flickers nearby.")),
            ImmutableArray.Create(
                new Choice("Take the lantern", firstId),
                new Choice("Keep walking", secondId)));

        Assert.Equal(first, second);
        Assert.Equal(first.GetHashCode(), second.GetHashCode());
    }

    [Fact]
    public void EntryCode_RejectsNullText()
    {
        Assert.Throws<ArgumentNullException>(() => new EntryCode(null!));
    }

    [Fact]
    public void Paragraph_RejectsNullText()
    {
        Assert.Throws<ArgumentNullException>(() => new Paragraph(null!));
    }

    [Fact]
    public void Paragraph_WithExpressionRejectsNullText()
    {
        Assert.Throws<ArgumentNullException>(() => new Paragraph("Valid") with { Text = null! });
    }

    [Fact]
    public void Choice_RejectsDefaultTarget()
    {
        Assert.Throws<ArgumentException>(() => new Choice("Continue", default));
    }

    [Fact]
    public void Entry_RejectsDefaultParagraphs()
    {
        var id = new EntryId(new ActId("1"), new ChapterId("2"), new SceneId("3"), new EntryCode("4A"));

        Assert.Throws<ArgumentException>(() => new Entry(id, default, ImmutableArray<Choice>.Empty));
    }

    [Fact]
    public void Entry_RejectsDefaultId()
    {
        Assert.Throws<ArgumentException>(() => new Entry(default, ImmutableArray<Paragraph>.Empty, ImmutableArray<Choice>.Empty));
    }

    [Fact]
    public void Entry_WithExpressionRejectsDefaultChoices()
    {
        var id = new EntryId(new ActId("1"), new ChapterId("2"), new SceneId("3"), new EntryCode("4A"));
        var entry = new Entry(id, ImmutableArray<Paragraph>.Empty, ImmutableArray<Choice>.Empty);

        Assert.Throws<ArgumentException>(() => entry with { Choices = default });
    }
}
