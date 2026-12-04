using FluentAssertions;
using Gamebook.Infrastructure.BookPreferences;

namespace Gamebook.Infrastructure.Tests.Unit.BookPreferences;

public partial class PerUserNamedMutexTests
{
    public sealed class GetMutexName : PerUserNamedMutexTests
    {
        [Fact]
        public void Should_DeriveAStableGlobalPerUserMutexNameWithoutExposingTheSid()
        {
            var firstUserName = DatabaseSelectionPreferenceStore.PerUserNamedMutex.GetMutexName(
                "S-1-5-21-100-200-300-400");
            var sameUserName = DatabaseSelectionPreferenceStore.PerUserNamedMutex.GetMutexName(
                "S-1-5-21-100-200-300-400");
            var otherUserName = DatabaseSelectionPreferenceStore.PerUserNamedMutex.GetMutexName(
                "S-1-5-21-500-600-700-800");

            firstUserName.Should().StartWith(@"Global\Gamebook.DatabaseSelectionPreferenceStore.v1.");
            sameUserName.Should().Be(firstUserName);
            otherUserName.Should().NotBe(firstUserName);
            firstUserName.Should().NotContain("S-1-5-21-100-200-300-400");
        }
    }
}
