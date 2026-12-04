using FluentAssertions;
using Gamebook.Domain.Entries;

namespace Gamebook.Domain.Tests.Entries;

public partial class EntryCodeTests
{
    public sealed class Constructor : EntryCodeTests
    {
        [Fact]
        public void Should_RejectNullCodeText()
        {
            FluentActions.Invoking(() => new EntryCode(null!)).Should().ThrowExactly<ArgumentNullException>();
        }
    }
}
