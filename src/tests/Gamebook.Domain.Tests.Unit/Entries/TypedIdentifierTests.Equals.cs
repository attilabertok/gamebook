using FluentAssertions;
using Gamebook.Domain.Entries;

namespace Gamebook.Domain.Tests.Entries;

public partial class TypedIdentifierTests
{
    public new sealed class Equals : TypedIdentifierTests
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
    }
}
