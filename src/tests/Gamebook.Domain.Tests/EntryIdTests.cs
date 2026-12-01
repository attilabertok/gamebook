using FluentAssertions;
using Gamebook.Domain.Ids;
using GameBook.Testing.Common.AutoData;

namespace Gamebook.Domain.Tests;

public sealed class EntryIdTests
{
    [Fact]
    public void Should_CompareTypedIdentifiersByValue()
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
    public void Should_RejectValueAccess_When_ATypedIdentifierIsUninitialized()
    {
        FluentActions.Invoking(() => _ = default(ActId).Value).Should().ThrowExactly<InvalidOperationException>();
        FluentActions.Invoking(() => _ = default(ChapterId).Value).Should().ThrowExactly<InvalidOperationException>();
        FluentActions.Invoking(() => _ = default(SceneId).Value).Should().ThrowExactly<InvalidOperationException>();
        FluentActions.Invoking(() => _ = default(EntryCode).Value).Should().ThrowExactly<InvalidOperationException>();
    }

    [Fact]
    public void Should_CompareEntryIdentifiersByTheirComponents()
    {
        var first = new EntryId(new ActId("1"), new ChapterId("2"), new SceneId("3"), new EntryCode("4A"));
        var second = new EntryId(new ActId("1"), new ChapterId("2"), new SceneId("3"), new EntryCode("4A"));
        var different = new EntryId(new ActId("1"), new ChapterId("2"), new SceneId("3"), new EntryCode("4B"));

        second.Should().Be(first);
        different.Should().NotBe(first);
    }

    [Theory]
    [GamebookAutoData]
    public void Should_RejectConstruction_When_AnyComponentIsUninitialized(ActId act, ChapterId chapter, SceneId scene, EntryCode code)
    {
        FluentActions.Invoking(() => new EntryId(default, chapter, scene, code)).Should().ThrowExactly<ArgumentException>();
        FluentActions.Invoking(() => new EntryId(act, default, scene, code)).Should().ThrowExactly<ArgumentException>();
        FluentActions.Invoking(() => new EntryId(act, chapter, default, code)).Should().ThrowExactly<ArgumentException>();
        FluentActions.Invoking(() => new EntryId(act, chapter, scene, default)).Should().ThrowExactly<ArgumentException>();
    }

    [Fact]
    public void Should_RejectComponentAccess_When_TheEntryIdentifierIsUninitialized()
    {
        FluentActions.Invoking(() => _ = default(EntryId).Act).Should().ThrowExactly<InvalidOperationException>();
    }
}
