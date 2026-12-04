using FluentAssertions;

namespace Gamebook.Infrastructure.Tests.Unit.BookPreferences;

public partial class DatabaseSelectionPreferenceStoreTests
{
    public sealed class Load : DatabaseSelectionPreferenceStoreTests
    {
        [Fact]
        public void Should_DeleteThePreferenceAndReturnNoSelection_When_PreferenceIsInaccessible()
        {
            var files = new UnreadablePreferenceFileSystem(preferencePath);
            var store = CreateStore(files);

            var selection = store.Load();

            selection.Should().BeNull();
            files.DeleteAttempts.Should().Be(1);
        }

        [Fact]
        public void Should_ReturnNoSelection_When_ExclusiveAccessTimesOut()
        {
            var store = CreateStore(access: new TimingOutExclusiveAccess());

            store.Load().Should().BeNull();
        }
    }
}
