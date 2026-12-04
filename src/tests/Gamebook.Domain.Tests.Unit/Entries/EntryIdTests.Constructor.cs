using FluentAssertions;
using Gamebook.Domain.Entries;
using Gamebook.Testing.Common.AutoData;

namespace Gamebook.Domain.Tests.Entries;

public partial class EntryIdTests
{
    public sealed class Constructor : EntryIdTests
    {
        [Theory]
        [GamebookAutoData]
        public void Should_RejectConstruction_When_AnyComponentIsUninitialized(ActId act, ChapterId chapter, SceneId scene, EntryCode code)
        {
            FluentActions.Invoking(() => new EntryId(default, chapter, scene, code)).Should().ThrowExactly<ArgumentException>();
            FluentActions.Invoking(() => new EntryId(act, default, scene, code)).Should().ThrowExactly<ArgumentException>();
            FluentActions.Invoking(() => new EntryId(act, chapter, default, code)).Should().ThrowExactly<ArgumentException>();
            FluentActions.Invoking(() => new EntryId(act, chapter, scene, default)).Should().ThrowExactly<ArgumentException>();
        }
    }
}
