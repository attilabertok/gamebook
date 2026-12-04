using FluentAssertions;
using Gamebook.Domain.Entries;

namespace Gamebook.Domain.Tests.Entries;

public partial class EntryIdTests
{
    public new sealed class Equals : EntryIdTests
    {
        [Fact]
        public void Should_CompareEntryIdentifiersByTheirComponents()
        {
            var first = new EntryId(new ActId("1"), new ChapterId("2"), new SceneId("3"), new EntryCode("4A"));
            var second = new EntryId(new ActId("1"), new ChapterId("2"), new SceneId("3"), new EntryCode("4A"));
            var different = new EntryId(new ActId("1"), new ChapterId("2"), new SceneId("3"), new EntryCode("4B"));

            second.Should().Be(first);
            different.Should().NotBe(first);
        }
    }
}
